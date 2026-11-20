using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class CurriculumCategoryDto
    {
        public string Category { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
        public List<CurriculumTopicSummaryDto> Topics { get; set; } = new();
    }

    public class CurriculumTopicSummaryDto
    {
        public string Name { get; set; } = string.Empty;
        public int QuestionCount { get; set; }
    }
}
