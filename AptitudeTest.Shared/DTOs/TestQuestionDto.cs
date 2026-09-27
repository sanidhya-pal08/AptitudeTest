using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class TestQuestionDto
    {
        public Guid QuestionId { get; set; }
        public string QuestionText { get; set; }
        public string? ImageUrl { get; set; }
        public string Difficulty { get; set; }
        public List<QuestionOptionDto> Options { get; set; } = new();
        public int DisplayOrder { get; set; }
        // CorrectAnswerId intentionally omitted while test is in progress
    }
}
