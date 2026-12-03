using AptitudeTest.Shared.Interfaces;
using System;

namespace AptitudeTest.Domain.Entities
{
    public class TestConfiguration : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid CandidateUserId { get; set; }
        public CandidateProfile? Owner { get; set; }
        public Guid CreatedByAdminUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Admin-configured parameters
        public int TotalQuestions { get; set; }
        public int EasyCount { get; set; }
        public int MediumCount { get; set; }
        public int HardCount { get; set; }
        public string CategoryCountsJson { get; set; } = string.Empty; // JSON map: category -> question count
        public int EasyPercentage { get; set; } = 0;
        public int MediumPercentage { get; set; } = 0;
        public int HardPercentage { get; set; } = 0;
        public string TopicsJson { get; set; } = string.Empty; // JSON array of topic names
        public int TimeLimitMinutes { get; set; } = 45;
        public bool NegativeMarkingEnabled { get; set; }
        public bool ShuffleQuestions { get; set; } = true;
        public bool ShuffleOptions { get; set; } = true;

        // Integrity settings
        public bool EnableIntegrityChecks { get; set; } = false;
        public bool DetectTabSwitch { get; set; } = true;
        public bool BlockCopyPaste { get; set; } = true;
        public bool RequireFullscreen { get; set; } = true;
        public int MaxWarnings { get; set; } = 3;

        // Strict 1:1 link — null until candidate clicks "Start Test"
        public Guid? GeneratedTestId { get; set; }
        public Test? GeneratedTest { get; set; }
    }
}
