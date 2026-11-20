using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class DashboardResponseDto
    {
        // Top Widgets
        public int TotalQuestionsSolved { get; set; }
        public int EasyPercentage { get; set; }
        public int MediumPercentage { get; set; }
        public int HardPercentage { get; set; }
        
        public decimal AverageScore { get; set; }
        public decimal ScoreTrend { get; set; } // e.g. +2.4
        
        public int GlobalRankPercentage { get; set; } // e.g. 5
        public int TotalCandidates { get; set; }

        // Recent Tests
        public List<RecentTestDto> RecentTests { get; set; } = new();

        // Pending Test
        public Guid? ActiveTestId { get; set; }
        public Guid? PendingConfigId { get; set; }
        public RecentTestDto? PendingTestDetails { get; set; }
        public bool HasPendingTest => ActiveTestId.HasValue || PendingConfigId.HasValue;
    }

    public class RecentTestDto
    {
        public Guid TestId { get; set; }
        public DateTime Date { get; set; }
        public string Topics { get; set; } = string.Empty;
        public string DominantDifficulty { get; set; } = string.Empty; // Easy, Medium, Hard
        public decimal Score { get; set; }
        public int TotalQuestions { get; set; }
        public TimeSpan? TimeTaken { get; set; }
        public int TimeLimitMinutes { get; set; } = 45;
        public bool IsAutoSubmitted { get; set; }
    }
}
