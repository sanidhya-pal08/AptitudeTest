using AptitudeTest.Shared.Enums;
namespace AptitudeTest.Domain.Entities
{
    public class QuestionStatByCategory
    {
        public Guid Id { get; set; }
        public Guid CandidateProfileUserId { get; set; }
        public string Category { get; set; }
        public Difficulty Difficulty { get; set; }
        public int Count { get; set; }
    }

}



