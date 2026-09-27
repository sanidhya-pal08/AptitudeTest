using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class DashboardResponseDto
    {
        public int Points { get; set; }
        public string Level { get; set; }
        public decimal Accuracy { get; set; }
        public decimal AverageScore { get; set; }
        public int IncompleteTestsCount { get; set; }
        public int CompletedTestsCount { get; set; }
        public List<CategoryStatDto> QuestionStatsByCategory { get; set; } = new();
    }
}
