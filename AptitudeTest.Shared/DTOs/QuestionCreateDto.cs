using AptitudeTest.Shared.Enums;
namespace AptitudeTest.Shared.DTOs
{
    public class QuestionCreateDto
    {
        public string Category { get; set; }
        public string SubTopic { get; set; }
        public int Difficulty { get; set; } // 0=Easy, 1=Medium, 2=Hard
        public string QuestionText { get; set; }
        public List<string> ImageUrls { get; set; } = new();
        public List<string> Options { get; set; } = new();
        public int CorrectOptionIndex { get; set; } // index into Options
        public string? Explanation { get; set; }
    }
}


