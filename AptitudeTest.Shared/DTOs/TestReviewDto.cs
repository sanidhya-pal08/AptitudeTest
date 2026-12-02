using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class TestReviewDto
    {
        public Guid TestId { get; set; }
        public string Topics { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
        public int CorrectAnswers { get; set; }
        public int IncorrectAnswers { get; set; }
        public int UnansweredCount { get; set; }
        public int FlaggedCount { get; set; }
        public decimal FinalScore { get; set; }
        public decimal Percentage { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
        public int TimeLimitMinutes { get; set; }
        public TimeSpan? TimeTaken { get; set; }
        public bool IsAutoSubmitted { get; set; }
        public string SubmissionReason { get; set; } = "Manual";
        public bool EnableIntegrityChecks { get; set; }
        public int WarningCount { get; set; }
        public int MaxWarnings { get; set; }
        public bool IntegrityDisqualified { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool AnswersNotRecorded { get; set; } = false;
        public List<TestIntegrityEventSummaryDto> IntegrityEvents { get; set; } = new();
        public List<TestReviewQuestionDto> Questions { get; set; } = new();
    }

    public class TestIntegrityEventSummaryDto
    {
        public string EventType { get; set; } = string.Empty;
        public DateTime TimestampUtc { get; set; }
        public double? TimeSpentAwaySeconds { get; set; }
        public int WarningNumber { get; set; }
        public string? Details { get; set; }
    }

    public class TestReviewQuestionDto
    {
        public Guid QuestionId { get; set; }
        public int DisplayOrder { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public List<string> ImageUrls { get; set; } = new();
        public string Category { get; set; } = string.Empty;
        public string SubTopic { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public string? Explanation { get; set; }
        public Guid? SelectedOptionId { get; set; }
        public Guid? CorrectOptionId { get; set; }
        public string Status { get; set; } = "Unanswered"; // "Correct", "Incorrect", "Unanswered"
        public decimal MarksAwarded { get; set; } // +1.0, -0.25, 0.0
        public bool IsFlagged { get; set; }
        public List<ReviewOptionDto> Options { get; set; } = new();
    }

    public class ReviewOptionDto
    {
        public Guid Id { get; set; }
        public string OptionText { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsCorrect { get; set; }
        public bool IsSelected { get; set; }
    }
}
