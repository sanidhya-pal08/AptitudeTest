using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class PagedQuestionsResponseDto
    {
        public List<QuestionResponseDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int EasyCount { get; set; }
        public int MediumCount { get; set; }
        public int HardCount { get; set; }
        public List<string> AvailableCategories { get; set; } = new();
        public List<string> AvailableTopics { get; set; } = new();
    }

    public class PagedCandidateTestHistoryDto
    {
        public List<CandidateTestRecordDto> Items { get; set; } = new();
        public int FilteredCount { get; set; }
        public int AllCount { get; set; }
        public int AttemptedCount { get; set; }
        public int UnattemptedCount { get; set; }
    }

    public class PagedRecentTestsDto
    {
        public List<RecentTestDto> Items { get; set; } = new();
        public int FilteredCount { get; set; }
        public int TotalCompletedCount { get; set; }
    }

    public class PagedUsersResponseDto
    {
        public List<UserSummaryDto> Items { get; set; } = new();
        public int FilteredCount { get; set; }
        public int AdminCount { get; set; }
        public int CandidateCount { get; set; }
    }
}
