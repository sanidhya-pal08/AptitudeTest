using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class SubmitTestRequestDto
    {
        public Dictionary<Guid, Guid> Answers { get; set; } = new(); // QuestionId -> SelectedOptionId
        public TimeSpan TimeTaken { get; set; }
        public bool IsAutoSubmitted { get; set; }
        public string? SubmissionReason { get; set; }
    }
}
