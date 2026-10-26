using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class TestResponseDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public int NumberOfQuestions { get; set; }
        public string Status { get; set; }
        public string Topics { get; set; } = string.Empty;
        public bool NegativeMarkingEnabled { get; set; }
        public decimal? PercentageScore { get; set; }
        public int? OverallScore { get; set; }
        public int TimeLimitMinutes { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? DeadlineUtc { get; set; }
        public DateTime ServerTimeUtc { get; set; }
        public int RemainingSeconds { get; set; }
        public Dictionary<Guid, Guid> SavedAnswers { get; set; } = new();
        public List<TestQuestionDto> Questions { get; set; } = new();
    }
}
