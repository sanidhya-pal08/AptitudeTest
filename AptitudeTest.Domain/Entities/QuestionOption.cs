namespace AptitudeTest.Domain.Entities
{
    public class QuestionOption
    {
        public Guid Id { get; set; }
        public Guid QuestionId { get; set; }
        public Question Question { get; set; }
        public string OptionText { get; set; }
        public int DisplayOrder { get; set; }
    }
}
