using AptitudeTest.Shared.Interfaces;

namespace AptitudeTest.Domain.Entities
{
    public class TestQuestion : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid TestId { get; set; }
        public Test Test { get; set; }
        public Guid QuestionId { get; set; }
        public Question Question { get; set; }
        public int DisplayOrder { get; set; }
    }
}



