using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Infrastructure.Helpers;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly AptitudeTestDbContext _context;

        public DashboardService(AptitudeTestDbContext context)
        {
            _context = context;
        }

        private static string ParseDominantDifficulty(string? difficultyDistribution)
        {
            if (string.IsNullOrEmpty(difficultyDistribution)) return "Medium";
            int e = 0, m = 0, h = 0;
            foreach (var part in difficultyDistribution.Split(','))
            {
                var kv = part.Trim().Split(':');
                if (kv.Length == 2 && int.TryParse(kv[1], out int val))
                {
                    if (kv[0].Equals("E", StringComparison.OrdinalIgnoreCase)) e = val;
                    else if (kv[0].Equals("M", StringComparison.OrdinalIgnoreCase)) m = val;
                    else if (kv[0].Equals("H", StringComparison.OrdinalIgnoreCase)) h = val;
                }
            }
            if (h >= m && h >= e && h > 0) return "Hard";
            if (e >= m && e >= h && e > 0) return "Easy";
            return "Medium";
        }

        private static RecentTestDto MapToRecentTestDto(AptitudeTest.Domain.Entities.Test t, TopicLookupData topicLookup) => new()
        {
            TestId = t.Id,
            Date = t.CompletedAt ?? t.StartedAt ?? (t.CreatedAt != default ? t.CreatedAt : DateTime.UtcNow),
            Topics = TopicDisplayHelper.ResolveTopicsDisplay(topicLookup, t.Id, t.QuestionsPerTopic, t.TopicsIncluded),
            DominantDifficulty = ParseDominantDifficulty(t.DifficultyDistribution),
            Score = t.OverallScore ?? 0m,
            TotalQuestions = t.NumberOfQuestions,
            TimeTaken = t.ElapsedTime,
            TimeLimitMinutes = t.TimeLimitMinutes,
            IsAutoSubmitted = t.IsAutoSubmitted
        };

        public async Task<DashboardResponseDto> GetCandidateDashboardAsync(Guid candidateUserId)
        {
            var completedQuery = _context.Tests
                .AsNoTracking()
                .Where(t => t.UserId == candidateUserId && t.Status == AptitudeTest.Shared.Enums.TestStatus.Completed);

            // 1. Aggregate summary metrics directly in SQL without loading every test row
            int totalCompletedCount = await completedQuery.CountAsync();
            int totalQuestionsSolved = totalCompletedCount > 0
                ? await completedQuery.SumAsync(t => t.NumberOfQuestions)
                : 0;

            decimal? rawAvg = await completedQuery
                .Where(t => t.PercentageScore.HasValue)
                .AverageAsync(t => t.PercentageScore);
            decimal averageScore = rawAvg.HasValue ? Math.Round(rawAvg.Value, 1) : 0.0m;

            // 2. Fetch only the 6 most recent tests for the mini score bar chart & score trend
            var latestSix = await completedQuery
                .OrderByDescending(t => t.CompletedAt ?? t.StartedAt ?? t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(6)
                .ToListAsync();

            decimal scoreTrend = 0.0m;
            if (latestSix.Count >= 2 && latestSix[0].PercentageScore.HasValue && latestSix[1].PercentageScore.HasValue)
            {
                scoreTrend = Math.Round(latestSix[0].PercentageScore!.Value - latestSix[1].PercentageScore!.Value, 1);
            }

            // 3. Active / Pending test check
            var activeTest = await _context.Tests
                .AsNoTracking()
                .OrderByDescending(t => t.StartedAt ?? t.CreatedAt)
                .FirstOrDefaultAsync(t => t.UserId == candidateUserId && t.Status != AptitudeTest.Shared.Enums.TestStatus.Completed);

            var pendingConfig = activeTest == null
                ? await _context.TestConfigurations
                    .AsNoTracking()
                    .OrderByDescending(tc => tc.CreatedAt)
                    .FirstOrDefaultAsync(tc => tc.CandidateUserId == candidateUserId && tc.GeneratedTestId == null)
                : null;

            // 4. Difficulty distribution via SQL GroupBy
            int easyCount = 0, mediumCount = 0, hardCount = 0;
            if (totalQuestionsSolved > 0)
            {
                var diffGroups = await _context.TestQuestions
                    .AsNoTracking()
                    .Where(tq => tq.Test.UserId == candidateUserId &&
                                 tq.Test.Status == AptitudeTest.Shared.Enums.TestStatus.Completed &&
                                 tq.Question != null)
                    .GroupBy(tq => tq.Question.Difficulty)
                    .Select(g => new { Difficulty = g.Key, Count = g.Count() })
                    .ToListAsync();

                easyCount = diffGroups.FirstOrDefault(g => g.Difficulty == AptitudeTest.Shared.Enums.Difficulty.Easy)?.Count ?? 0;
                mediumCount = diffGroups.FirstOrDefault(g => g.Difficulty == AptitudeTest.Shared.Enums.Difficulty.Medium)?.Count ?? 0;
                hardCount = diffGroups.FirstOrDefault(g => g.Difficulty == AptitudeTest.Shared.Enums.Difficulty.Hard)?.Count ?? 0;
            }

            int easyPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)easyCount / totalQuestionsSolved * 100) : 0;
            int mediumPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)mediumCount / totalQuestionsSolved * 100) : 0;
            int hardPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)hardCount / totalQuestionsSolved * 100) : 0;

            // 5. Global Rank calculation (lightweight UserId projection only)
            var rankedProfileIds = await _context.CandidateProfiles
                .AsNoTracking()
                .OrderByDescending(p => p.Points)
                .ThenByDescending(p => p.Accuracy)
                .Select(p => p.UserId)
                .ToListAsync();

            int totalCandidates = rankedProfileIds.Count;
            int globalRankPercentage = 0;

            if (totalCompletedCount > 0 && totalCandidates > 0)
            {
                int candidateIndex = rankedProfileIds.IndexOf(candidateUserId);
                int rank = candidateIndex >= 0 ? candidateIndex + 1 : totalCandidates;
                globalRankPercentage = (int)Math.Max(1, Math.Ceiling((double)rank / totalCandidates * 100));
            }

            // 6. Recent 6 tests for mini chart bars only (full history is lazy-loaded via paged endpoint)
            var topicTestIds = latestSix.Select(t => t.Id).ToList();
            if (activeTest != null) topicTestIds.Add(activeTest.Id);
            var topicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, topicTestIds);

            var chartTests = latestSix.Select(t => MapToRecentTestDto(t, topicLookup)).ToList();

            RecentTestDto? pendingDetails = null;
            if (activeTest != null)
            {
                pendingDetails = new RecentTestDto
                {
                    TestId = activeTest.Id,
                    Topics = TopicDisplayHelper.ResolveTopicsDisplay(topicLookup, activeTest.Id, activeTest.QuestionsPerTopic, activeTest.TopicsIncluded),
                    TotalQuestions = activeTest.NumberOfQuestions,
                    TimeLimitMinutes = activeTest.TimeLimitMinutes
                };
            }
            else if (pendingConfig != null)
            {
                pendingDetails = new RecentTestDto
                {
                    TestId = pendingConfig.Id,
                    Topics = TopicDisplayHelper.ResolveTopicsDisplay(topicLookup, null, pendingConfig.CategoryCountsJson, pendingConfig.TopicsJson),
                    TotalQuestions = pendingConfig.TotalQuestions,
                    TimeLimitMinutes = pendingConfig.TimeLimitMinutes
                };
            }

            return new DashboardResponseDto
            {
                ActiveTestId = activeTest?.Id,
                PendingConfigId = pendingConfig?.Id,
                PendingTestDetails = pendingDetails,
                TotalQuestionsSolved = totalQuestionsSolved,
                EasyPercentage = easyPercentage,
                MediumPercentage = mediumPercentage,
                HardPercentage = hardPercentage,
                AverageScore = averageScore,
                ScoreTrend = scoreTrend,
                GlobalRankPercentage = globalRankPercentage,
                TotalCandidates = totalCandidates,
                RecentTests = chartTests
            };
        }

        public async Task<PagedRecentTestsDto> GetCandidateTestHistoryPagedAsync(
            Guid candidateUserId,
            string dateFilter,
            bool sortDesc,
            int page,
            int pageSize,
            int tzOffsetMinutes)
        {
            var safePageSize = Math.Clamp(pageSize, 1, 50);

            var baseQuery = _context.Tests
                .AsNoTracking()
                .Where(t => t.UserId == candidateUserId && t.Status == AptitudeTest.Shared.Enums.TestStatus.Completed);

            int totalCompletedCount = await baseQuery.CountAsync();

            var localNow = DateTime.UtcNow.AddMinutes(tzOffsetMinutes);
            var utcTodayStart = localNow.Date.AddMinutes(-tzOffsetMinutes);

            IQueryable<AptitudeTest.Domain.Entities.Test> filteredQuery = dateFilter switch
            {
                "Today" => baseQuery.Where(t =>
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) >= utcTodayStart &&
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) < utcTodayStart.AddDays(1)),
                "Past7Days" => baseQuery.Where(t =>
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) >= utcTodayStart.AddDays(-7)),
                "Past30Days" => baseQuery.Where(t =>
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) >= utcTodayStart.AddDays(-30)),
                "ThisYear" => baseQuery.Where(t =>
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) >= new DateTime(localNow.Year, 1, 1).AddMinutes(-tzOffsetMinutes) &&
                    (t.CompletedAt ?? t.StartedAt ?? t.CreatedAt) < new DateTime(localNow.Year + 1, 1, 1).AddMinutes(-tzOffsetMinutes)),
                _ => baseQuery
            };

            int filteredCount = await filteredQuery.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / safePageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var orderedQuery = sortDesc
                ? filteredQuery.OrderByDescending(t => t.CompletedAt ?? t.StartedAt ?? t.CreatedAt).ThenByDescending(t => t.Id)
                : filteredQuery.OrderBy(t => t.CompletedAt ?? t.StartedAt ?? t.CreatedAt).ThenBy(t => t.Id);

            var pagedEntities = await orderedQuery
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .ToListAsync();

            var pagedTopicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, pagedEntities.Select(t => t.Id));

            return new PagedRecentTestsDto
            {
                Items = pagedEntities.Select(t => MapToRecentTestDto(t, pagedTopicLookup)).ToList(),
                FilteredCount = filteredCount,
                TotalCompletedCount = totalCompletedCount
            };
        }
    }
}
