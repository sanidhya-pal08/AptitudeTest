using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.Enums;

namespace AptitudeTest.Domain.Entities
{
    public class Test : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid UserId { get; set; } // owning candidate
        public CandidateProfile Owner { get; set; }
        public int NumberOfQuestions { get; set; }
        public TimeSpan? ElapsedTime { get; set; }
        public decimal? PercentageScore { get; set; }
        public decimal? OverallScore { get; set; }
        public TestStatus Status { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
        public DateTime? CompletedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int TimeLimitMinutes { get; set; } = 45;
        public DateTime? StartedAt { get; set; }
        public DateTime? DeadlineUtc { get; set; }
        public bool IsAutoSubmitted { get; set; }
        public string? CurrentAnswersJson { get; set; }
        public string? FlaggedQuestionIdsJson { get; set; }
        public string? QuestionOrderJson { get; set; }
        public string? OptionOrdersJson { get; set; }
        public bool ShuffleQuestions { get; set; } = true;
        public bool ShuffleOptions { get; set; } = true;

        public bool EnableIntegrityChecks { get; set; } = false;
        public bool DetectTabSwitch { get; set; } = true;
        public bool BlockCopyPaste { get; set; } = true;
        public bool RequireFullscreen { get; set; } = true;
        public int MaxWarnings { get; set; } = 3;
        public int WarningCount { get; set; } = 0;
        public bool IntegrityDisqualified { get; set; } = false;
        public string SubmissionReason { get; set; } = "Manual"; // "Manual", "TimerExpiry", "IntegrityViolation"

        public Guid CreatedByAdminUserId { get; set; }
        public Guid? TestConfigurationId { get; set; }
        public string TopicsIncluded { get; set; } = string.Empty; // JSON
        public string QuestionsPerTopic { get; set; } = string.Empty; // JSON
        public string DifficultyDistribution { get; set; } = string.Empty; // JSON

        public ICollection<TestQuestion> AssignedQuestions { get; set; } = new List<TestQuestion>();
        public ICollection<TestIntegrityEvent> IntegrityEvents { get; set; } = new List<TestIntegrityEvent>();
    }
}
