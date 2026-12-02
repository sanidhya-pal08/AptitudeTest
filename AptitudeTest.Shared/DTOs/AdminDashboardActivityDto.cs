using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class AdminDashboardActivityDto
    {
        public List<AdminCandidateRankingDto> TopCandidates { get; set; } = new();
        public int TotalCandidates { get; set; }
        public int ActiveCandidates { get; set; }
        public int TotalPointsAwarded { get; set; }
        public decimal OverallAverageScore { get; set; }

        // Kept for backwards compatibility if needed
        public List<AdminTestGroupDto> AttendedTests { get; set; } = new();
        public List<AdminTestGroupDto> UnattendedTests { get; set; } = new();
        public int TotalAttendedCandidates { get; set; }
        public int TotalUnattendedCandidates { get; set; }
    }

    public class AdminCandidateRankingDto
    {
        public int Rank { get; set; }
        public Guid UserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Level { get; set; } = "Beginner";
        public int Points { get; set; }
        public decimal Accuracy { get; set; }
        public int TestsCompleted { get; set; }
        public int TestsAssigned { get; set; }
        public int AttemptedCount { get; set; }
        public int UnattemptedCount { get; set; }
        public decimal? AverageScore { get; set; }
        public List<CandidateTestRecordDto> Tests { get; set; } = new();
    }

    public class CandidateTestRecordDto
    {
        public Guid TestId { get; set; }
        public string Title { get; set; } = "General Aptitude";
        public List<string> Topics { get; set; } = new();
        public string Status { get; set; } = "Unattempted"; // "Attempted", "Unattempted", "In Progress", "Disqualified"
        public bool IsAttempted { get; set; }
        public decimal? OverallScore { get; set; }
        public decimal? PercentageScore { get; set; }
        public int NumberOfQuestions { get; set; }
        public int TimeLimitMinutes { get; set; }
        public TimeSpan? ElapsedTime { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
        public int WarningCount { get; set; }
        public bool IntegrityDisqualified { get; set; }
        public string SubmissionReason { get; set; } = "Manual";
    }

    public class AdminTestGroupDto
    {
        public string GroupKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public List<string> Topics { get; set; } = new();
        public int NumberOfQuestions { get; set; }
        public int TimeLimitMinutes { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
        public string DifficultyDistribution { get; set; } = string.Empty;
        public int CandidateCount { get; set; }
        public decimal? AverageScore { get; set; }
        public DateTime CreatedAt { get; set; }

        public List<AdminTestCandidateDto> Candidates { get; set; } = new();
    }

    public class AdminTestCandidateDto
    {
        public Guid TestId { get; set; }
        public Guid CandidateUserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Level { get; set; } = "Beginner";
        public string Status { get; set; } = "Assigned";
        public decimal? PercentageScore { get; set; }
        public decimal? OverallScore { get; set; }
        public int NumberOfQuestions { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public TimeSpan? ElapsedTime { get; set; }
        public int WarningCount { get; set; }
        public bool IntegrityDisqualified { get; set; }
        public string SubmissionReason { get; set; } = "Manual";
    }
}
