using System;

namespace AptitudeTest.Shared.DTOs
{
    public class TestResultDto
    {
        public int TotalQuestions { get; set; }
        public int CorrectAnswers { get; set; }
        public int IncorrectAnswers { get; set; }
        public decimal FinalScore { get; set; }
        public decimal Percentage { get; set; }
        public int PointsEarned { get; set; }
        public string NewLevel { get; set; } = string.Empty;
        public bool IsAutoSubmitted { get; set; }
        public string SubmissionReason { get; set; } = "Manual";
        public bool IntegrityDisqualified { get; set; }
        public int WarningCount { get; set; }
        public int TimeLimitMinutes { get; set; }
    }
}
