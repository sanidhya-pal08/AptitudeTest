using System;

namespace AptitudeTest.Shared.Interfaces
{
    public enum TenantResolutionMode
    {
        Unresolved = 0,
        Scoped = 1,
        PlatformBypass = 2
    }

    public interface ITenantService
    {
        TenantResolutionMode Mode { get; }
        string TenantId { get; }
        string TenantName { get; }
        bool AllowGlobalQuestionBank { get; }

        /// <summary>
        /// Returns the active TenantId when in Scoped mode (or PlatformTenantId when in PlatformBypass),
        /// or string.Empty if Unresolved.
        /// </summary>
        string GetTenantId();

        /// <summary>
        /// Returns the active TenantId when strictly in Scoped mode, throwing if Unresolved or in PlatformBypass.
        /// </summary>
        string GetRequiredTenantId();

        IDisposable BeginScopedTenant(string tenantId, string? tenantName = null, bool allowGlobalQuestionBank = true);
        IDisposable BeginPlatformBypass();
    }
}
