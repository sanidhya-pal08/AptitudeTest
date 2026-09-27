using System;

namespace AptitudeTest.Shared.DTOs
{
    public class AnswerDto
    {
        public Guid QuestionId { get; set; }
        public Guid? SelectedOptionId { get; set; } 
    }
}
