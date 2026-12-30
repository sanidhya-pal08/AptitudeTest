using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Infrastructure.Helpers;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Enums;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class AdminService : IAdminService
    {
        private readonly AptitudeTestDbContext _context;

        public AdminService(AptitudeTestDbContext context)
        {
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
            // Strictly scoped to active tenant by EF query filters and SQL RLS
            var candidateRoleId = await _context.Roles
                .AsNoTracking()
                .Where(r => r.Name == AppRoles.Candidate)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync();

            var candidatesQuery = _context.Users.AsNoTracking();
            if (candidateRoleId.HasValue)
            {
                candidatesQuery = from u in _context.Users.AsNoTracking()
                                  join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                  where ur.RoleId == candidateRoleId.Value
                                  select u;
            }

            var candidates = await candidatesQuery
                .OrderBy(c => c.Email)
                .ToListAsync();

            var candidateIds = candidates.Select(c => c.Id).ToList();

            var profiles = candidateIds.Any()
                ? await _context.CandidateProfiles
                    .AsNoTracking()
                    .Where(p => candidateIds.Contains(p.UserId))
                    .ToDictionaryAsync(p => p.UserId)
                : new Dictionary<Guid, CandidateProfile>();

            return candidates.Select(c => new CandidateSummaryDto
            {
                UserId = c.Id,
                DisplayName = GetDisplayName(c),
                Email = c.Email ?? c.UserName ?? "candidate@test.com",
                Level = profiles.TryGetValue(c.Id, out var profile) ? profile.Level.ToString() : "Beginner",
                TenantId = c.TenantId
            }).ToList();
        }

        public async Task<List<UserSummaryDto>> GetAllUsersAsync()
        {
            // Join in SQL inside the tenant filter; exclude SuperAdmin accounts from tenant directory views
            var rows = await (from u in _context.Users.AsNoTracking()
                              join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId into urJoin
                              from ur in urJoin.DefaultIfEmpty()
                              join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id into rJoin
                              from r in rJoin.DefaultIfEmpty()
                              where r == null || r.Name != AppRoles.SuperAdmin
                              orderby u.Email
                              select new UserSummaryDto
                              {
                                  UserId = u.Id,
                                  Email = u.Email ?? string.Empty,
                                  Role = r != null && !string.IsNullOrEmpty(r.Name) ? r.Name : AppRoles.Candidate,
                                  TenantId = u.TenantId
                              })
                              .ToListAsync();

            return rows;
        }

        public async Task<PagedUsersResponseDto> GetUsersPagedAsync(
            string role,
            string? search,
            int page,
            int pageSize)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            var roles = await _context.Roles
                .AsNoTracking()
                .Where(r => r.Name == AppRoles.TenantAdmin || r.Name == AppRoles.Candidate)
                .Select(r => new { r.Id, r.Name })
                .ToListAsync();

            var tenantAdminRoleId = roles.FirstOrDefault(r => r.Name == AppRoles.TenantAdmin)?.Id;
            var candidateRoleId = roles.FirstOrDefault(r => r.Name == AppRoles.Candidate)?.Id;

            var scopedUsers = _context.Users.AsNoTracking();

            var adminUsersQuery = from u in scopedUsers
                                  join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                  where tenantAdminRoleId.HasValue && ur.RoleId == tenantAdminRoleId.Value
                                  select u;

            var candidateUsersQuery = from u in scopedUsers
                                      join ur in _context.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                      where candidateRoleId.HasValue && ur.RoleId == candidateRoleId.Value
                                      select u;

            var adminCount = await adminUsersQuery.CountAsync();
            var candidateCount = await candidateUsersQuery.CountAsync();

            bool isAdminRole = string.Equals(role, AppRoles.TenantAdmin, StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);

            var query = isAdminRole ? adminUsersQuery : candidateUsersQuery;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u => u.Email != null && u.Email.Contains(term));
            }

            var filteredCount = await query.CountAsync();

            var items = await query
                .OrderBy(u => u.Email)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(u => new UserSummaryDto
                {
                    UserId = u.Id,
                    Email = u.Email ?? string.Empty,
                    Role = isAdminRole ? AppRoles.TenantAdmin : AppRoles.Candidate,
                    TenantId = u.TenantId
                })
                .ToListAsync();

            return new PagedUsersResponseDto
            {
                Items = items,
                FilteredCount = filteredCount,
                AdminCount = adminCount,
                CandidateCount = candidateCount
            };
        }

        private static bool IsTestAttempted(TestStatus status, bool integrityDisqualified, decimal? percentageScore) =>
            status == TestStatus.Completed || integrityDisqualified || percentageScore.HasValue;

        public async Task<AdminDashboardActivityDto> GetDashboardActivityAsync()
        {
            var result = new AdminDashboardActivityDto();

            var testSummaries = await _context.Tests
                .AsNoTracking()
                .Select(t => new
                {
                    t.UserId,
                    t.Status,
                    t.IntegrityDisqualified,
                    t.PercentageScore
                })
                .ToListAsync();

            var attendedSummaries = testSummaries
                .Where(t => IsTestAttempted(t.Status, t.IntegrityDisqualified, t.PercentageScore))
                .ToList();

            var unattendedCount = testSummaries.Count - attendedSummaries.Count;
            result.TotalAttendedCandidates = attendedSummaries.Count;
            result.TotalUnattendedCandidates = unattendedCount;

            if (attendedSummaries.Any(t => t.PercentageScore.HasValue))
            {
                result.OverallAverageScore = Math.Round(
                    attendedSummaries.Where(t => t.PercentageScore.HasValue).Average(t => t.PercentageScore!.Value), 1);
            }

            var topProfiles = await _context.CandidateProfiles
                .AsNoTracking()
                .Include(p => p.User)
                .OrderByDescending(p => p.Points)
                .ThenByDescending(p => p.Accuracy)
                .Take(100)
                .ToListAsync();

            var testsByCandidate = testSummaries
                .GroupBy(t => t.UserId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var unstartedConfigsByCandidate = await _context.TestConfigurations
                .AsNoTracking()
                .Where(tc => tc.GeneratedTestId == null)
                .GroupBy(tc => tc.CandidateUserId)
                .Select(g => new { CandidateUserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CandidateUserId, x => x.Count);

            result.TotalCandidates = topProfiles.Count;
            result.TotalPointsAwarded = topProfiles.Sum(p => p.Points);

            result.TopCandidates = topProfiles.Select(p =>
            {
                var candTests = testsByCandidate.TryGetValue(p.UserId, out var list) ? list : new();
                var completed = candTests
                    .Where(t => IsTestAttempted(t.Status, t.IntegrityDisqualified, t.PercentageScore))
                    .ToList();

                int pendingConfigCount = unstartedConfigsByCandidate.TryGetValue(p.UserId, out var cfgCount) ? cfgCount : 0;
                int attemptedCount = completed.Count;
                int unattemptedCount = (candTests.Count - attemptedCount) + pendingConfigCount;

                var avg = completed.Any(t => t.PercentageScore.HasValue)
                    ? Math.Round(completed.Where(t => t.PercentageScore.HasValue).Average(t => t.PercentageScore!.Value), 1)
                    : (decimal?)null;

                var computedAccuracy = avg ?? Math.Round(p.Accuracy, 1);

                return new AdminCandidateRankingDto
                {
                    UserId = p.UserId,
                    DisplayName = GetDisplayName(p.User),
                    Email = p.User?.Email ?? p.User?.UserName ?? "candidate@test.com",
                    Level = p.Level.ToString(),
                    Points = p.Points,
                    Accuracy = computedAccuracy,
                    TestsCompleted = attemptedCount,
                    TestsAssigned = attemptedCount + unattemptedCount,
                    AttemptedCount = attemptedCount,
                    UnattemptedCount = unattemptedCount,
                    AverageScore = avg,
                    Tests = new List<CandidateTestRecordDto>()
                };
            })
            .OrderByDescending(c => c.Points)
            .ThenByDescending(c => c.Accuracy)
            .ThenByDescending(c => c.TestsCompleted)
            .ToList();

            result.ActiveCandidates = result.TopCandidates.Count(c => c.TestsCompleted > 0);

            int currentRank = 1;
            foreach (var candidate in result.TopCandidates)
            {
                candidate.Rank = currentRank++;
            }

            return result;
        }

        public async Task<PagedCandidateTestHistoryDto> GetCandidateTestHistoryPagedAsync(
            Guid candidateUserId,
            string filter,
            int page,
            int pageSize)
        {
            var safePageSize = Math.Clamp(pageSize, 1, 50);

            bool candidateInScope = await _context.CandidateProfiles
                .AsNoTracking()
                .AnyAsync(c => c.UserId == candidateUserId);

            if (!candidateInScope)
            {
                throw new UnauthorizedAccessException("Candidate does not exist in your organization.");
            }

            var testKeys = await _context.Tests
                .AsNoTracking()
                .Where(t => t.UserId == candidateUserId)
                .Select(t => new
                {
                    t.Id,
                    IsAttempted = t.Status == TestStatus.Completed || t.IntegrityDisqualified || t.PercentageScore.HasValue,
                    SortDate = t.CompletedAt ?? t.StartedAt ?? t.CreatedAt
                })
                .ToListAsync();

            var configKeys = await _context.TestConfigurations
                .AsNoTracking()
                .Where(tc => tc.CandidateUserId == candidateUserId && tc.GeneratedTestId == null)
                .Select(tc => new
                {
                    tc.Id,
                    IsAttempted = false,
                    SortDate = tc.CreatedAt
                })
                .ToListAsync();

            var combinedKeys = testKeys
                .Select(x => new { x.Id, IsConfig = false, x.IsAttempted, SortDate = x.SortDate == default ? DateTime.UtcNow : x.SortDate })
                .Concat(configKeys.Select(x => new { x.Id, IsConfig = true, x.IsAttempted, SortDate = x.SortDate == default ? DateTime.UtcNow : x.SortDate }))
                .OrderByDescending(x => x.SortDate)
                .ToList();

            int allCount = combinedKeys.Count;
            int attemptedCount = combinedKeys.Count(x => x.IsAttempted);
            int unattemptedCount = allCount - attemptedCount;

            var filteredKeys = filter switch
            {
                "Attempted" => combinedKeys.Where(x => x.IsAttempted).ToList(),
                "Unattempted" => combinedKeys.Where(x => !x.IsAttempted).ToList(),
                _ => combinedKeys
            };

            int filteredCount = filteredKeys.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling((double)filteredCount / safePageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var pageSlice = filteredKeys
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .ToList();

            var testIds = pageSlice.Where(x => !x.IsConfig).Select(x => x.Id).ToList();
            var configIds = pageSlice.Where(x => x.IsConfig).Select(x => x.Id).ToList();

            var testsById = testIds.Any()
                ? await _context.Tests
                    .AsNoTracking()
                    .Where(t => testIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id)
                : new Dictionary<Guid, Test>();

            var configsById = configIds.Any()
                ? await _context.TestConfigurations
                    .AsNoTracking()
                    .Where(tc => configIds.Contains(tc.Id))
                    .ToDictionaryAsync(tc => tc.Id)
                : new Dictionary<Guid, TestConfiguration>();

            var topicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, testIds);

            var items = new List<CandidateTestRecordDto>(pageSlice.Count);
            foreach (var entry in pageSlice)
            {
                if (!entry.IsConfig && testsById.TryGetValue(entry.Id, out var t))
                {
                    bool isAttempted = IsTestAttempted(t.Status, t.IntegrityDisqualified, t.PercentageScore);
                    string status = isAttempted
                        ? (t.IntegrityDisqualified ? "Disqualified" : "Attempted")
                        : (t.Status == TestStatus.InProgress ? "In Progress" : "Unattempted");
                    var resolvedTopics = TopicDisplayHelper.ResolveTopics(topicLookup, t.Id, t.QuestionsPerTopic, t.TopicsIncluded);

                    items.Add(new CandidateTestRecordDto
                    {
                        TestId = t.Id,
                        Title = string.Join(", ", resolvedTopics),
                        Topics = resolvedTopics,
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
                    });
                }
                else if (entry.IsConfig && configsById.TryGetValue(entry.Id, out var tc))
                {
                    var resolvedTopics = TopicDisplayHelper.ResolveTopics(topicLookup, null, tc.CategoryCountsJson, tc.TopicsJson);

                    items.Add(new CandidateTestRecordDto
                    {
                        TestId = tc.Id,
                        Title = string.Join(", ", resolvedTopics),
                        Topics = resolvedTopics,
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
                    });
                }
            }

            return new PagedCandidateTestHistoryDto
            {
                Items = items,
                FilteredCount = filteredCount,
                AllCount = allCount,
                AttemptedCount = attemptedCount,
                UnattemptedCount = unattemptedCount
            };
        }
    }
}
