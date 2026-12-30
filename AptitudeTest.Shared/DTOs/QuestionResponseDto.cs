using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class QuestionResponseDto
    {
        public Guid Id { get; set; }
        public string TenantId { get; set; } = string.Empty;
        public bool IsGlobal { get; set; }
        public bool IsModifiedFromGlobal { get; set; }
        public bool IsEditableByCurrentTenant { get; set; } = true;
        public string Category { get; set; } = string.Empty;
        public string SubTopic { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public string QuestionText { get; set; } = string.Empty;
        public List<string> ImageUrls { get; set; } = new();
        public List<QuestionOptionDto> Options { get; set; } = new();
        public Guid? CorrectAnswerId { get; set; }
        public string? Explanation { get; set; }
        public bool Status { get; set; } = true;
    }
}
