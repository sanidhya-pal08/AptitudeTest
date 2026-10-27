using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class ReorderQuestionsRequestDto
    {
        public List<Guid> QuestionIds { get; set; } = new();
    }
}
