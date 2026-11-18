using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Enums;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class AdminService : IAdminService
    {
        private readonly UserManager<User> _userManager;
        private readonly AptitudeTestDbContext _context;

        public AdminService(UserManager<User> userManager, AptitudeTestDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        private static string GetDisplayName(User? user)
        {
            if (user == null) return "Candidate";
            if (!string.IsNullOrWhiteSpace(user.UserName) && !user.UserName.Contains('@'))
            {
                return user.UserName;
            }
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                var prefix = user.Email.Split('@')[0];
                return char.ToUpper(prefix[0]) + (prefix.Length > 1 ? prefix.Substring(1) : "");
            }
            return "Candidate";
        }

        public async Task<List<CandidateSummaryDto>> GetCandidatesAsync()
        {
            // We bypass the Tenant filter here to allow the Admin to see candidates across all tenants for assignment
            var candidates = await _context.Users
                .IgnoreQueryFilters()
                .ToListAsync();

            // We filter candidates by checking UserRoles manually since IgnoreQueryFilters() with UserManager is tricky
            var candidateRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == "Candidate");
            if (candidateRole != null)
            {
                var candidateUserIds = await _context.UserRoles
                    .Where(ur => ur.RoleId == candidateRole.Id)
                    .Select(ur => ur.UserId)
                    .ToListAsync();
                
                candidates = candidates.Where(c => candidateUserIds.Contains(c.Id)).ToList();
            }

            var candidateIds = candidates.Select(c => c.Id).ToList();

            var profiles = await _context.CandidateProfiles
                .IgnoreQueryFilters()
                .Where(p => candidateIds.Contains(p.UserId))
                .ToDictionaryAsync(p => p.UserId);

            return candidates.Select(c => new CandidateSummaryDto
            {
                UserId = c.Id,
                DisplayName = GetDisplayName(c),
                Email = c.Email ?? c.UserName ?? "candidate@test.com",
                Level = profiles.ContainsKey(c.Id) ? profiles[c.Id].Level.ToString() : "Beginner",
                TenantId = string.IsNullOrEmpty(c.TenantId) ? "Unknown Tenant" : c.TenantId
            }).ToList();
        }

        public async Task<List<UserSummaryDto>> GetAllUsersAsync()
        {
            var users = await _context.Users
                .IgnoreQueryFilters()
                .OrderBy(u => u.Email)
                .ToListAsync();

            var userRoles = await _context.UserRoles.ToListAsync();
            var roles = await _context.Roles.ToDictionaryAsync(r => r.Id, r => r.Name);

            var result = new List<UserSummaryDto>();
            foreach (var user in users)
            {
                var roleId = userRoles.FirstOrDefault(ur => ur.UserId == user.Id)?.RoleId;
                var roleName = (roleId != null && roles.ContainsKey(roleId.Value)) ? roles[roleId.Value] : "Candidate";

                result.Add(new UserSummaryDto
                {
                    UserId = user.Id,
                    Email = user.Email ?? string.Empty,
                    Role = roleName,
                    TenantId = string.IsNullOrEmpty(user.TenantId) ? "DefaultTenant" : user.TenantId
                });
            }

            return result;
        }

        public async Task<AdminDashboardActivityDto> GetDashboardActivityAsync()
        {
            var tests = await _context.Tests
                .IgnoreQueryFilters()
                .Include(t => t.Owner)
                    .ThenInclude(p => p.User)
                .ToListAsync();

            var result = new AdminDashboardActivityDto();

            string ParseTopicsTitle(string? topicsJson)
            {
                if (string.IsNullOrWhiteSpace(topicsJson)) return "General Aptitude Assessment";
                try
                {
                    var list = JsonSerializer.Deserialize<List<string>>(topicsJson);
                    if (list != null && list.Any())
                    {
                        return string.Join(", ", list);
                    }
                }
                catch { }
                return topicsJson;
            }

            List<string> ParseTopicsList(string? topicsJson)
            {
                if (string.IsNullOrWhiteSpace(topicsJson)) return new List<string> { "General Aptitude" };
                try
                {
                    var list = JsonSerializer.Deserialize<List<string>>(topicsJson);
                    if (list != null && list.Any()) return list;
                }
                catch { }
                return new List<string> { topicsJson };
            }

            AdminTestCandidateDto MapCandidate(Test t)
            {
                return new AdminTestCandidateDto
                {
                    TestId = t.Id,
                    CandidateUserId = t.UserId,
                    DisplayName = GetDisplayName(t.Owner?.User),
                    Email = t.Owner?.User?.Email ?? t.Owner?.User?.UserName ?? "candidate@test.com",
                    Level = t.Owner?.Level.ToString() ?? "Beginner",
                    Status = t.Status.ToString(),
                    PercentageScore = t.PercentageScore,
                    OverallScore = t.OverallScore,
                    NumberOfQuestions = t.NumberOfQuestions,
                    StartedAt = t.StartedAt,
                    CompletedAt = t.CompletedAt,
                    ElapsedTime = t.ElapsedTime,
                    WarningCount = t.WarningCount,
                    IntegrityDisqualified = t.IntegrityDisqualified,
                    SubmissionReason = t.SubmissionReason ?? "Manual"
                };
            }

            // 1. Separate into Attended vs Unattended
            // Attended tests: candidate has finished or submitted (or has score)
            var attendedList = tests
                .Where(t => t.Status == TestStatus.Completed || t.IntegrityDisqualified || t.PercentageScore != null)
                .ToList();

            // Unattended tests: candidate was assigned or started and hasn't finished
            var unattendedList = tests
                .Where(t => t.Status == TestStatus.Assigned || (t.Status == TestStatus.InProgress && t.PercentageScore == null))
                .ToList();

            // Group by test template / configuration: Topics, NumberOfQuestions, TimeLimitMinutes, NegativeMarking
            var attendedGroups = attendedList
                .GroupBy(t => new
                {
                    Topics = t.TopicsIncluded ?? "",
                    t.NumberOfQuestions,
                    t.TimeLimitMinutes,
                    t.NegativeMarkingEnabled
                });

            foreach (var grp in attendedGroups)
            {
                var first = grp.First();
                var topics = ParseTopicsList(first.TopicsIncluded);
                var title = ParseTopicsTitle(first.TopicsIncluded);

                // SORTED ACCORDING TO SCORE (highest first):
                var candidatesSorted = grp
                    .Select(MapCandidate)
                    .OrderByDescending(c => c.PercentageScore ?? -1)
                    .ThenByDescending(c => c.OverallScore ?? -1)
                    .ToList();

                var avg = grp.Where(t => t.PercentageScore.HasValue).Select(t => t.PercentageScore!.Value).DefaultIfEmpty(0).Average();

                result.AttendedTests.Add(new AdminTestGroupDto
                {
                    GroupKey = $"{first.TopicsIncluded}_{first.NumberOfQuestions}_{first.TimeLimitMinutes}",
                    Title = title,
                    Topics = topics,
                    NumberOfQuestions = first.NumberOfQuestions,
                    TimeLimitMinutes = first.TimeLimitMinutes,
                    NegativeMarkingEnabled = first.NegativeMarkingEnabled,
                    DifficultyDistribution = first.DifficultyDistribution ?? "",
                    CandidateCount = candidatesSorted.Count,
                    AverageScore = Math.Round(avg, 1),
                    CreatedAt = grp.Max(t => t.CompletedAt ?? t.StartedAt ?? (t.CreatedAt != default ? t.CreatedAt : DateTime.UtcNow)),
                    Candidates = candidatesSorted
                });
            }

            var unattendedGroups = unattendedList
                .GroupBy(t => new
                {
                    Topics = t.TopicsIncluded ?? "",
                    t.NumberOfQuestions,
                    t.TimeLimitMinutes,
                    t.NegativeMarkingEnabled
                });

            var rng = new Random();

            foreach (var grp in unattendedGroups)
            {
                var first = grp.First();
                var topics = ParseTopicsList(first.TopicsIncluded);
                var title = ParseTopicsTitle(first.TopicsIncluded);

                // RANDOM ORDER (as requested for unattended):
                var candidatesRandom = grp
                    .Select(MapCandidate)
                    .OrderBy(_ => rng.Next())
                    .ToList();

                result.UnattendedTests.Add(new AdminTestGroupDto
                {
                    GroupKey = $"{first.TopicsIncluded}_{first.NumberOfQuestions}_{first.TimeLimitMinutes}",
                    Title = title,
                    Topics = topics,
                    NumberOfQuestions = first.NumberOfQuestions,
                    TimeLimitMinutes = first.TimeLimitMinutes,
                    NegativeMarkingEnabled = first.NegativeMarkingEnabled,
                    DifficultyDistribution = first.DifficultyDistribution ?? "",
                    CandidateCount = candidatesRandom.Count,
                    CreatedAt = grp.Max(t => t.CreatedAt != default ? t.CreatedAt : (t.StartedAt ?? DateTime.UtcNow)),
                    Candidates = candidatesRandom
                });
            }

            // Sort unattended test cards according to date created (latest first) as explicitly requested
            result.UnattendedTests = result.UnattendedTests.OrderByDescending(t => t.CreatedAt).ToList();
            result.AttendedTests = result.AttendedTests.OrderByDescending(t => t.CreatedAt).ToList();

            result.TotalAttendedCandidates = attendedList.Count;
            result.TotalUnattendedCandidates = unattendedList.Count;
            if (attendedList.Any(t => t.PercentageScore.HasValue))
            {
                result.OverallAverageScore = Math.Round(attendedList.Where(t => t.PercentageScore.HasValue).Average(t => t.PercentageScore!.Value), 1);
            }

            // 3. Top Candidates Ranking by Points
            var topProfiles = await _context.CandidateProfiles
                .IgnoreQueryFilters()
                .Include(p => p.User)
                .Include(p => p.Tests)
                .OrderByDescending(p => p.Points)
                .ThenByDescending(p => p.Accuracy)
                .Take(100)
                .ToListAsync();

            // Include unstarted TestConfigurations (lazy configs not yet generated into Tests)
            var unstartedConfigs = await _context.TestConfigurations
                .IgnoreQueryFilters()
                .Where(tc => tc.GeneratedTestId == null)
                .ToListAsync();

            var configsByCandidate = unstartedConfigs
                .GroupBy(tc => tc.CandidateUserId)
                .ToDictionary(g => g.Key, g => g.ToList());

            result.TotalCandidates = topProfiles.Count;
            result.ActiveCandidates = topProfiles.Count(p => p.Tests.Any(t => t.Status == TestStatus.Completed || t.PercentageScore.HasValue));
            result.TotalPointsAwarded = topProfiles.Sum(p => p.Points);

            int currentRank = 1;
            result.TopCandidates = topProfiles.Select(p =>
            {
                var completed = p.Tests
                    .Where(t => t.Status == TestStatus.Completed || t.IntegrityDisqualified || t.PercentageScore.HasValue)
                    .ToList();

                var avg = completed.Any(t => t.PercentageScore.HasValue)
                    ? Math.Round(completed.Where(t => t.PercentageScore.HasValue).Average(t => t.PercentageScore!.Value), 1)
                    : (decimal?)null;

                var candidateTests = p.Tests
                    .Select(t =>
                    {
                        bool isAttempted = t.Status == TestStatus.Completed || t.IntegrityDisqualified || t.PercentageScore.HasValue;
                        string status = isAttempted 
                            ? (t.IntegrityDisqualified ? "Disqualified" : "Attempted")
                            : (t.Status == TestStatus.InProgress ? "In Progress" : "Unattempted");

                        return new CandidateTestRecordDto
                        {
                            TestId = t.Id,
                            Title = ParseTopicsTitle(t.TopicsIncluded),
                            Topics = ParseTopicsList(t.TopicsIncluded),
                            Status = status,
                            IsAttempted = isAttempted,
                            OverallScore = t.OverallScore,
                            PercentageScore = t.PercentageScore.HasValue ? Math.Round(t.PercentageScore.Value, 1) : null,
                            NumberOfQuestions = t.NumberOfQuestions,
                            TimeLimitMinutes = t.TimeLimitMinutes,
                            ElapsedTime = t.ElapsedTime,
                            StartedAt = t.StartedAt,
                            CompletedAt = t.CompletedAt,
                            CreatedAt = t.CreatedAt != default ? t.CreatedAt : (t.StartedAt ?? DateTime.UtcNow),
                            NegativeMarkingEnabled = t.NegativeMarkingEnabled,
                            WarningCount = t.WarningCount,
                            IntegrityDisqualified = t.IntegrityDisqualified,
                            SubmissionReason = t.SubmissionReason ?? "Manual"
                        };
                    })
                    .ToList();

                if (configsByCandidate.TryGetValue(p.UserId, out var pendingConfigs))
                {
                    candidateTests.AddRange(pendingConfigs.Select(tc => new CandidateTestRecordDto
                    {
                        TestId = tc.Id,
                        Title = ParseTopicsTitle(tc.TopicsJson),
                        Topics = ParseTopicsList(tc.TopicsJson),
                        Status = "Unattempted",
                        IsAttempted = false,
                        OverallScore = null,
                        PercentageScore = null,
                        NumberOfQuestions = tc.TotalQuestions,
                        TimeLimitMinutes = tc.TimeLimitMinutes,
                        ElapsedTime = null,
                        StartedAt = null,
                        CompletedAt = null,
                        CreatedAt = tc.CreatedAt != default ? tc.CreatedAt : DateTime.UtcNow,
                        NegativeMarkingEnabled = tc.NegativeMarkingEnabled,
                        WarningCount = 0,
                        IntegrityDisqualified = false,
                        SubmissionReason = "Manual"
                    }));
                }

                candidateTests = candidateTests
                    .OrderByDescending(t => t.CompletedAt ?? t.StartedAt ?? t.CreatedAt)
                    .ToList();

                return new AdminCandidateRankingDto
                {
                    Rank = currentRank++,
                    UserId = p.UserId,
                    DisplayName = GetDisplayName(p.User),
                    Email = p.User?.Email ?? p.User?.UserName ?? "candidate@test.com",
                    Level = p.Level.ToString(),
                    Points = p.Points,
                    Accuracy = Math.Round(p.Accuracy, 1),
                    TestsCompleted = completed.Count,
                    TestsAssigned = candidateTests.Count,
                    AverageScore = avg,
                    Tests = candidateTests
                };
            }).ToList();

            return result;
        }
    }
}
