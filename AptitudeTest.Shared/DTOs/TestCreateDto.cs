namespace AptitudeTest.Shared.DTOs
{
    public class TestCreateDto
    {
        public Guid CandidateUserId { get; set; }
        public List<string> Categories { get; set; } = new();
        public int EasyCount { get; set; }
        public int MediumCount { get; set; }
        public int HardCount { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
    }
}
