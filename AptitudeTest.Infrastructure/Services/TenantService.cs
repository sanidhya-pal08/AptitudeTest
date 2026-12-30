using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using System;
using System.Collections.Generic;

namespace AptitudeTest.Infrastructure.Services
{
    public class TenantService : ITenantService
    {
        private sealed record TenantScopeFrame(
            TenantResolutionMode Mode,
            string TenantId,
            string TenantName,
            bool AllowGlobalQuestionBank);

        private sealed class ScopeHandle : IDisposable
        {
            private readonly TenantService _owner;
            private readonly TenantScopeFrame _expectedFrame;
            private bool _disposed;

            public ScopeHandle(TenantService owner, TenantScopeFrame expectedFrame)
            {
                _owner = owner;
                _expectedFrame = expectedFrame;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.PopFrame(_expectedFrame);
            }
        }

        private readonly object _sync = new();
        private readonly Stack<TenantScopeFrame> _frames = new();

        private static readonly TenantScopeFrame UnresolvedFrame = new(
            TenantResolutionMode.Unresolved,
            AppRoles.UnresolvedTenantId,
            string.Empty,
            false);

        private TenantScopeFrame CurrentFrame
        {
            get
            {
                lock (_sync)
                {
                    return _frames.Count > 0 ? _frames.Peek() : UnresolvedFrame;
                }
            }
        }

        public TenantResolutionMode Mode => CurrentFrame.Mode;
        public string TenantId => CurrentFrame.TenantId;
        public string TenantName => CurrentFrame.TenantName;
        public bool AllowGlobalQuestionBank => CurrentFrame.AllowGlobalQuestionBank;

        public string GetTenantId()
        {
            var frame = CurrentFrame;
            return frame.Mode == TenantResolutionMode.Unresolved ? string.Empty : frame.TenantId;
        }

        public string GetRequiredTenantId()
        {
            var frame = CurrentFrame;
            if (frame.Mode != TenantResolutionMode.Scoped || string.IsNullOrWhiteSpace(frame.TenantId))
            {
                throw new UnauthorizedAccessException("An active tenant scope is required for this operation.");
            }
            return frame.TenantId;
        }

        public IDisposable BeginScopedTenant(string tenantId, string? tenantName = null, bool allowGlobalQuestionBank = true)
        {
            if (string.IsNullOrWhiteSpace(tenantId))
            {
                throw new ArgumentException("Tenant ID cannot be empty when entering scoped tenant mode.", nameof(tenantId));
            }

            var normalized = NormalizeTenantIdentifier(tenantId);
            var frame = new TenantScopeFrame(
                TenantResolutionMode.Scoped,
                normalized,
                string.IsNullOrWhiteSpace(tenantName) ? normalized : tenantName.Trim(),
                allowGlobalQuestionBank);

            lock (_sync)
            {
                _frames.Push(frame);
            }

            return new ScopeHandle(this, frame);
        }

        public IDisposable BeginPlatformBypass()
        {
            var frame = new TenantScopeFrame(
                TenantResolutionMode.PlatformBypass,
                AppRoles.PlatformTenantId,
                "Platform Administration",
                true);

            lock (_sync)
            {
                _frames.Push(frame);
            }

            return new ScopeHandle(this, frame);
        }

        private void PopFrame(TenantScopeFrame expected)
        {
            lock (_sync)
            {
                if (_frames.Count > 0 && ReferenceEquals(_frames.Peek(), expected))
                {
                    _frames.Pop();
                    return;
                }

                // Defensive recovery if nested scopes were disposed out-of-order
                if (_frames.Contains(expected))
                {
                    var remaining = new List<TenantScopeFrame>();
                    while (_frames.Count > 0)
                    {
                        var top = _frames.Pop();
                        if (ReferenceEquals(top, expected)) break;
                        remaining.Add(top);
                    }
                    for (int i = remaining.Count - 1; i >= 0; i--)
                    {
                        _frames.Push(remaining[i]);
                    }
                }
            }
        }

        public static string NormalizeTenantIdentifier(string raw)
        {
            var trimmed = raw.Trim();
            if (string.Equals(trimmed, AppRoles.GlobalTenantId, StringComparison.OrdinalIgnoreCase))
                return AppRoles.GlobalTenantId;
            if (string.Equals(trimmed, AppRoles.PlatformTenantId, StringComparison.OrdinalIgnoreCase))
                return AppRoles.PlatformTenantId;
            return trimmed.ToLowerInvariant();
        }
    }
}
