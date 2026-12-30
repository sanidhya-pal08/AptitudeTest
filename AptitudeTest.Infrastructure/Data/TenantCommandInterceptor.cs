using AptitudeTest.Shared.Constants;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Data
{
    public sealed record TenantSessionState(string TenantId, bool IsPlatformBypass, bool AllowGlobal);

    /// <summary>
    /// Synchronizes SQL Server SESSION_CONTEXT on the underlying DbConnection before EF Core
    /// commands execute, and invalidates cached per-connection state whenever the connection opens
    /// or closes so pooled SQL resets never leave SESSION_CONTEXT uninitialized.
    /// </summary>
    public class TenantCommandInterceptor : DbCommandInterceptor, IDbConnectionInterceptor
    {
        private const string SyncCommandPrefix = "-- TenantSessionSync";

        private readonly ConditionalWeakTable<DbConnection, StrongBox<TenantSessionState>> _connectionStates = new();

        public void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            _connectionStates.Remove(connection);
        }

        public Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            _connectionStates.Remove(connection);
            return Task.CompletedTask;
        }

        public void ConnectionClosed(DbConnection connection, ConnectionEndEventData eventData)
        {
            _connectionStates.Remove(connection);
        }

        public Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
        {
            _connectionStates.Remove(connection);
            return Task.CompletedTask;
        }

        public void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
        {
            _connectionStates.Remove(connection);
        }

        public Task ConnectionFailedAsync(
            DbConnection connection,
            ConnectionErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            _connectionStates.Remove(connection);
            return Task.CompletedTask;
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            EnsureSessionContextSynced(command, eventData);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await EnsureSessionContextSyncedAsync(command, eventData, cancellationToken);
            return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result)
        {
            EnsureSessionContextSynced(command, eventData);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await EnsureSessionContextSyncedAsync(command, eventData, cancellationToken);
            return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result)
        {
            EnsureSessionContextSynced(command, eventData);
            return base.ScalarExecuting(command, eventData, result);
        }

        public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            await EnsureSessionContextSyncedAsync(command, eventData, cancellationToken);
            return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }

        private bool TryPrepareSyncCommand(
            DbCommand executingCommand,
            CommandEventData eventData,
            out TenantSessionState desiredState,
            out DbCommand? syncCmd)
        {
            desiredState = default!;
            syncCmd = null;

            if (eventData.Context is not AptitudeTestDbContext dbContext)
                return false;

            if (executingCommand.Connection is not DbConnection conn || conn.State != ConnectionState.Open)
                return false;

            if (executingCommand.CommandText.StartsWith(SyncCommandPrefix, StringComparison.Ordinal) ||
                executingCommand.CommandText.Contains("__EFMigrationsHistory", StringComparison.Ordinal))
                return false;

            desiredState = dbContext.GetCurrentSessionState();
            if (_connectionStates.TryGetValue(conn, out var box) && Equals(box.Value, desiredState))
                return false;

            syncCmd = BuildSyncCommand(conn, executingCommand.Transaction, desiredState);
            return true;
        }

        private void EnsureSessionContextSynced(DbCommand executingCommand, CommandEventData eventData)
        {
            if (!TryPrepareSyncCommand(executingCommand, eventData, out var desired, out var syncCmd) || syncCmd == null)
                return;

            using (syncCmd)
            {
                syncCmd.ExecuteNonQuery();
            }

            MarkSynced(executingCommand.Connection!, desired);
        }

        private async Task EnsureSessionContextSyncedAsync(
            DbCommand executingCommand,
            CommandEventData eventData,
            CancellationToken cancellationToken)
        {
            if (!TryPrepareSyncCommand(executingCommand, eventData, out var desired, out var syncCmd) || syncCmd == null)
                return;

            await using (syncCmd)
            {
                await syncCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            MarkSynced(executingCommand.Connection!, desired);
        }

        private void MarkSynced(DbConnection conn, TenantSessionState state)
        {
            var box = _connectionStates.GetOrCreateValue(conn);
            box.Value = state;
        }

        private static DbCommand BuildSyncCommand(DbConnection conn, DbTransaction? transaction, TenantSessionState state)
        {
            var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = $@"{SyncCommandPrefix}
EXEC sys.sp_set_session_context @key = N'TenantId', @value = @__rls_tid, @read_only = 0;
EXEC sys.sp_set_session_context @key = N'IsPlatformBypass', @value = @__rls_bypass, @read_only = 0;
EXEC sys.sp_set_session_context @key = N'AllowGlobal', @value = @__rls_global, @read_only = 0;";

            AddParameter(cmd, "@__rls_tid", DbType.String, 64, state.TenantId ?? AppRoles.UnresolvedTenantId);
            AddParameter(cmd, "@__rls_bypass", DbType.Boolean, 0, state.IsPlatformBypass);
            AddParameter(cmd, "@__rls_global", DbType.Boolean, 0, state.AllowGlobal);
            return cmd;
        }

        private static void AddParameter(DbCommand cmd, string name, DbType dbType, int size, object value)
        {
            var param = cmd.CreateParameter();
            param.ParameterName = name;
            param.DbType = dbType;
            if (size > 0) param.Size = size;
            param.Value = value;
            cmd.Parameters.Add(param);
        }
    }
}
