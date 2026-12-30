namespace AptitudeTest.Shared.Constants
{
    public static class AppRoles
    {
        public const string SuperAdmin = "SuperAdmin";
        public const string TenantAdmin = "TenantAdmin";
        public const string Candidate = "Candidate";

        public const string TenantAdminOrSuperAdmin = TenantAdmin + "," + SuperAdmin;

        public const string PlatformTenantId = "PLATFORM";
        public const string GlobalTenantId = "GLOBAL";
        public const string UnresolvedTenantId = "__UNRESOLVED__";

        public const string DefaultTenantSlug = "default";
        public const string LegacyDefaultTenantAlias = "DefaultTenant";

        public static readonly string[] ReservedTenantSlugs =
        {
            "platform",
            "global",
            "__unresolved__",
            "system",
            "superadmin",
            "admin",
            "api",
            "uploads"
        };

        public static bool IsReservedSlug(string? slug)
        {
            if (string.IsNullOrWhiteSpace(slug)) return true;
            var normalized = slug.Trim().ToLowerInvariant();
            return Array.Exists(ReservedTenantSlugs, s => string.Equals(s, normalized, StringComparison.OrdinalIgnoreCase));
        }
    }

    public static class AppPolicies
    {
        public const string RequireSuperAdmin = "RequireSuperAdmin";
        public const string RequireTenantAdmin = "RequireTenantAdmin";
        public const string RequireTenantAdminOrAbove = "RequireTenantAdminOrAbove";
    }
}
