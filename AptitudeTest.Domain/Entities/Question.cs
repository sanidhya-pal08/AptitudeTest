using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.Enums;
namespace AptitudeTest.Domain.Entities
{
    public class Question : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid? ParentGlobalQuestionId { get; set; }
        public bool IsDeletedOverride { get; set; } = false;
        public string Category { get; set; }
        public string SubTopic { get; set; }
        public Difficulty Difficulty { get; set; }
        public string QuestionText { get; set; }
        public List<string> ImageUrls { get; set; } = new();
        public Guid? CorrectAnswerId { get; set; } // FK to QuestionOption
        public string? Explanation { get; set; }
        public bool LockOptionOrder { get; set; } = false;
        public bool Status { get; set; } = true;

        public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
    }
}
