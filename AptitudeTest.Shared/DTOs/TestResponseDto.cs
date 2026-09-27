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
        public bool NegativeMarkingEnabled { get; set; }
        public decimal? PercentageScore { get; set; }
        public int? OverallScore { get; set; }
        public List<TestQuestionDto> Questions { get; set; } = new();
    }
}
