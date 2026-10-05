using AptitudeTest.Shared.Interfaces;
namespace AptitudeTest.Domain.Entities
{
    public class QuestionOption : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid QuestionId { get; set; }
        public Question Question { get; set; }
        public string OptionText { get; set; }
        public string? ImageUrl { get; set; }
        public int DisplayOrder { get; set; }
    }
}

