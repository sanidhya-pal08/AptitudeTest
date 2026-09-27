using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class TestSubmitDto
    {
        public List<AnswerDto> Answers { get; set; } = new();
    }
}
