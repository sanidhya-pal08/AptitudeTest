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
        public int? OverallScore { get; set; }
        public TestStatus Status { get; set; } // enum: Incomplete, Completed
        public bool NegativeMarkingEnabled { get; set; }
        public DateTime? CompletedAt { get; set; }

        public Guid CreatedByAdminUserId { get; set; }
        public string TopicsIncluded { get; set; } = string.Empty; // JSON
        public string QuestionsPerTopic { get; set; } = string.Empty; // JSON
        public string DifficultyDistribution { get; set; } = string.Empty; // JSON

        public ICollection<TestQuestion> AssignedQuestions { get; set; } = new List<TestQuestion>();
    }


}




