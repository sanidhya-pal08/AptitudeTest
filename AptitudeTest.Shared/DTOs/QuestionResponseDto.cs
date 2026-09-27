using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class QuestionResponseDto
    {
        public Guid Id { get; set; }
        public string Category { get; set; }
        public string SubTopic { get; set; }
        public string Difficulty { get; set; }
        public string QuestionText { get; set; }
        public string? ImageUrl { get; set; }
        public List<QuestionOptionDto> Options { get; set; } = new();
        public Guid? CorrectAnswerId { get; set; }
        public string? Explanation { get; set; }
        public string Status { get; set; }
    }
}
