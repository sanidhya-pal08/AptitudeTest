using System;

namespace AptitudeTest.Shared.DTOs
{
    public class ToggleFlagRequestDto
    {
        public Guid QuestionId { get; set; }
        public bool IsFlagged { get; set; }
    }
}
