using AptitudeTest.Shared.Enums;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class QuestionOptionInputDto
    {
        public string OptionText { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
    }

    public class QuestionCreateDto
    {
        public string Category { get; set; } = string.Empty;
        public string SubTopic { get; set; } = string.Empty;
        public int Difficulty { get; set; } // 0=Easy, 1=Medium, 2=Hard
        public string QuestionText { get; set; } = string.Empty;
        public List<string> ImageUrls { get; set; } = new();
        public List<string> Options { get; set; } = new();
        public List<QuestionOptionInputDto>? OptionDetails { get; set; }
        public int CorrectOptionIndex { get; set; } // index into Options
        public string? Explanation { get; set; }
    }
}


