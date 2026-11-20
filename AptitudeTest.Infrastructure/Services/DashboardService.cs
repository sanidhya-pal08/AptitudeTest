using AptitudeTest.Infrastructure.Data;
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

        public async Task<DashboardResponseDto> GetCandidateDashboardAsync(Guid candidateUserId)
        {
            // 1. Fetch all completed tests for this candidate to calculate accurate lifetime statistics
            var allCompletedTests = await _context.Tests
                .Where(t => t.UserId == candidateUserId && t.Status == AptitudeTest.Shared.Enums.TestStatus.Completed)
                .OrderByDescending(t => t.CompletedAt ?? t.StartedAt)
                .ThenByDescending(t => t.Id)
                .ToListAsync();

            // 2. Active / Pending test check (either an InProgress test or an unstarted TestConfiguration)
            var activeTest = await _context.Tests
                .OrderByDescending(t => t.StartedAt ?? t.CreatedAt)
                .FirstOrDefaultAsync(t => t.UserId == candidateUserId && t.Status != AptitudeTest.Shared.Enums.TestStatus.Completed);

            var pendingConfig = activeTest == null
                ? await _context.TestConfigurations
                    .OrderByDescending(tc => tc.CreatedAt)
                    .FirstOrDefaultAsync(tc => tc.CandidateUserId == candidateUserId && tc.GeneratedTestId == null)
                : null;

            // 3. Actual total questions solved
            int totalQuestionsSolved = allCompletedTests.Sum(t => t.NumberOfQuestions);

            // 4. Actual difficulty distribution percentages across completed tests
            int easyCount = 0;
            int mediumCount = 0;
            int hardCount = 0;

            if (totalQuestionsSolved > 0)
            {
                var completedTestIds = allCompletedTests.Select(t => t.Id).ToList();
                var questionDifficulties = await _context.TestQuestions
                    .Where(tq => completedTestIds.Contains(tq.TestId))
                    .Select(tq => tq.Question.Difficulty)
                    .ToListAsync();

                if (questionDifficulties.Any())
                {
                    easyCount = questionDifficulties.Count(d => d == AptitudeTest.Shared.Enums.Difficulty.Easy);
                    mediumCount = questionDifficulties.Count(d => d == AptitudeTest.Shared.Enums.Difficulty.Medium);
                    hardCount = questionDifficulties.Count(d => d == AptitudeTest.Shared.Enums.Difficulty.Hard);
                }
            }

            int easyPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)easyCount / totalQuestionsSolved * 100) : 0;
            int mediumPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)mediumCount / totalQuestionsSolved * 100) : 0;
            int hardPercentage = totalQuestionsSolved > 0 ? (int)Math.Round((double)hardCount / totalQuestionsSolved * 100) : 0;

            // 5. Actual average percentage score & score trend
            decimal averageScore = allCompletedTests.Any(t => t.PercentageScore.HasValue)
                ? Math.Round(allCompletedTests.Where(t => t.PercentageScore.HasValue).Average(t => t.PercentageScore!.Value), 1)
                : 0.0m;

            decimal scoreTrend = 0.0m;
            if (allCompletedTests.Count >= 2 && allCompletedTests[0].PercentageScore.HasValue && allCompletedTests[1].PercentageScore.HasValue)
            {
                scoreTrend = Math.Round(allCompletedTests[0].PercentageScore!.Value - allCompletedTests[1].PercentageScore!.Value, 1);
            }

            // 6. Actual Global Rank calculation among registered candidates
            var allProfiles = await _context.CandidateProfiles
                .OrderByDescending(p => p.Points)
                .ThenByDescending(p => p.Accuracy)
                .ToListAsync();

            int totalCandidates = allProfiles.Count;
            int globalRankPercentage = 0;

            if (allCompletedTests.Any() && totalCandidates > 0)
            {
                int candidateIndex = allProfiles.FindIndex(p => p.UserId == candidateUserId);
                int rank = candidateIndex >= 0 ? candidateIndex + 1 : totalCandidates;
                globalRankPercentage = (int)Math.Max(1, Math.Ceiling((double)rank / totalCandidates * 100));
            }

            // 7. Recent Tests (actual tests, ordered newest first)
            var recentTests = allCompletedTests.Select(t =>
            {
                string topicsDisplay = "General Aptitude";
                if (!string.IsNullOrWhiteSpace(t.TopicsIncluded))
                {
                    try
                    {
                        var topics = JsonSerializer.Deserialize<List<string>>(t.TopicsIncluded);
                        if (topics != null && topics.Any())
                        {
                            topicsDisplay = string.Join(", ", topics);
                        }
                    }
                    catch
                    {
                        topicsDisplay = t.TopicsIncluded.Trim('[', ']', '"');
                    }
                }

                string dominantDiff = "Medium";
                if (!string.IsNullOrEmpty(t.DifficultyDistribution))
                {
                    int e = 0, m = 0, h = 0;
                    var parts = t.DifficultyDistribution.Split(',');
                    foreach (var part in parts)
                    {
                        var kv = part.Trim().Split(':');
                        if (kv.Length == 2 && int.TryParse(kv[1], out int val))
                        {
                            if (kv[0].Equals("E", StringComparison.OrdinalIgnoreCase)) e = val;
                            else if (kv[0].Equals("M", StringComparison.OrdinalIgnoreCase)) m = val;
                            else if (kv[0].Equals("H", StringComparison.OrdinalIgnoreCase)) h = val;
                        }
                    }
                    if (h >= m && h >= e && h > 0) dominantDiff = "Hard";
                    else if (e >= m && e >= h && e > 0) dominantDiff = "Easy";
                    else dominantDiff = "Medium";
                }

                var testDate = t.CompletedAt ?? t.StartedAt ?? DateTime.UtcNow;
                return new RecentTestDto
                {
                    TestId = t.Id,
                    Date = testDate,
                    Topics = topicsDisplay,
                    DominantDifficulty = dominantDiff,
                    Score = t.OverallScore ?? 0m,
                    TotalQuestions = t.NumberOfQuestions,
                    TimeTaken = t.ElapsedTime,
                    TimeLimitMinutes = t.TimeLimitMinutes,
                    IsAutoSubmitted = t.IsAutoSubmitted
                };
            })
            .OrderByDescending(t => t.Date)
            .ToList();

            RecentTestDto? pendingDetails = null;
            if (activeTest != null)
            {
                string tDisplay = "General Aptitude";
                if (!string.IsNullOrWhiteSpace(activeTest.TopicsIncluded))
                {
                    try
                    {
                        var ts = JsonSerializer.Deserialize<List<string>>(activeTest.TopicsIncluded);
                        if (ts != null && ts.Any()) tDisplay = string.Join(", ", ts);
                    }
                    catch { tDisplay = activeTest.TopicsIncluded.Trim('[', ']', '"'); }
                }
                pendingDetails = new RecentTestDto
                {
                    TestId = activeTest.Id,
                    Topics = tDisplay,
                    TotalQuestions = activeTest.NumberOfQuestions,
                    TimeLimitMinutes = activeTest.TimeLimitMinutes
                };
            }
            else if (pendingConfig != null)
            {
                string tDisplay = "General Aptitude";
                if (!string.IsNullOrWhiteSpace(pendingConfig.TopicsJson))
                {
                    try
                    {
                        var ts = JsonSerializer.Deserialize<List<string>>(pendingConfig.TopicsJson);
                        if (ts != null && ts.Any()) tDisplay = string.Join(", ", ts);
                    }
                    catch { tDisplay = pendingConfig.TopicsJson.Trim('[', ']', '"'); }
                }
                pendingDetails = new RecentTestDto
                {
                    TestId = pendingConfig.Id,
                    Topics = tDisplay,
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
                RecentTests = recentTests
            };
        }
    }
}
