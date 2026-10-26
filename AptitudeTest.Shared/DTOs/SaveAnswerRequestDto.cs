using System;

namespace AptitudeTest.Shared.DTOs
{
    public class SaveAnswerRequestDto
    {
        public Guid QuestionId { get; set; }
        public Guid? SelectedOptionId { get; set; } // Null if unselecting
    }
}
