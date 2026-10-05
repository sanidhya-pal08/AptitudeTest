using System;

namespace AptitudeTest.Shared.DTOs
{
    public class QuestionOptionDto
    {
        public Guid Id { get; set; }
        public string OptionText { get; set; }
        public string? ImageUrl { get; set; }
        public int DisplayOrder { get; set; }
    }
}
