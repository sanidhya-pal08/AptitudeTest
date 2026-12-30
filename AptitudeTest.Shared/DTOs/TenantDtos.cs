using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace AptitudeTest.Shared.DTOs
{
    public class TenantSummaryDto
    {
        public Guid Id { get; set; }
        public string Slug { get; set; } = string.Empty;
        public string? LegacyAlias { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool UseSharedQuestionBank { get; set; }
        public int? MaxUsers { get; set; }
        public int StorageQuotaMb { get; set; }
        public long StorageUsedBytes { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public int AdminCount { get; set; }
        public int CandidateCount { get; set; }
        public int CustomQuestionCount { get; set; }
        public int TestCount { get; set; }
    }

    public class CreateTenantRequestDto
    {
        [Required]
        [MaxLength(64)]
        public string Slug { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public bool UseSharedQuestionBank { get; set; } = true;
        public int? MaxUsers { get; set; }
        public int StorageQuotaMb { get; set; } = 500;

        [EmailAddress]
        public string? InitialAdminEmail { get; set; }
        public string? InitialAdminPassword { get; set; }
    }

    public class AddTenantAdminRequestDto
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(6)]
        public string Password { get; set; } = string.Empty;
    }

    public class PlatformOverviewDto
    {
        public int TotalTenants { get; set; }
        public int ActiveTenants { get; set; }
        public int TotalAdmins { get; set; }
        public int TotalCandidates { get; set; }
        public int GlobalQuestions { get; set; }
        public int CustomQuestions { get; set; }
        public int TotalTests { get; set; }
        public List<TenantSummaryDto> Tenants { get; set; } = new();
    }
}
