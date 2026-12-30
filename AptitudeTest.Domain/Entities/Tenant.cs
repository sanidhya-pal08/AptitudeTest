using System;

namespace AptitudeTest.Domain.Entities
{
    public class Tenant
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Slug { get; set; } = string.Empty; // Canonical lowercase TenantId (e.g., "default", "acme")
        public string? LegacyAlias { get; set; } // Optional transition alias (e.g., "DefaultTenant")
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public bool UseSharedQuestionBank { get; set; } = true;
        public int? MaxUsers { get; set; }
        public int StorageQuotaMb { get; set; } = 500;
        public long StorageUsedBytes { get; set; } = 0;
        public string? BrandingJson { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
