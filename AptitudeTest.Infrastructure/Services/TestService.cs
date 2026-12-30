using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Infrastructure.Helpers;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Enums;
using AptitudeTest.Shared.Helpers;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class TestService : ITestService
    {
        private readonly AptitudeTestDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly IMediaUrlService _mediaUrlService;

        public TestService(AptitudeTestDbContext context, ITenantService tenantService, IMediaUrlService mediaUrlService)
        {
            _context = context;
            _tenantService = tenantService;
            _mediaUrlService = mediaUrlService;
        }

        public async Task<string> CreateAndAssignTestAsync(CreateTestRequestDto request, Guid adminUserId)
        {
            const int MIN_QUESTIONS = 10;
            const int MAX_QUESTIONS = 100;

            if (request.CandidateUserIds == null || !request.CandidateUserIds.Any())
                throw new ArgumentException("At least one candidate must be selected.");

            if (request.Topics == null || !request.Topics.Any())
                throw new ArgumentException("At least one topic must be selected.");

            bool usesCategoryAllocation = request.CategoryQuestionCounts != null &&
                                          request.CategoryQuestionCounts.Any(kv => kv.Value != 0);

            int totalQuestions;
            int easyCount;
            int mediumCount;
            int hardCount;
            int easyPct = 0;
            int mediumPct = 0;
            int hardPct = 0;
            string categoryCountsJson = string.Empty;

            if (usesCategoryAllocation)
            {
                var normalizedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in request.CategoryQuestionCounts!)
                {
                    if (kv.Value < 0)
                        throw new ArgumentException($"Question count for '{kv.Key}' cannot be negative.");
                    if (kv.Value > 0)
                        normalizedCounts[kv.Key.Trim()] = kv.Value;
                }

                totalQuestions = normalizedCounts.Values.Sum();
                if (totalQuestions < MIN_QUESTIONS || totalQuestions > MAX_QUESTIONS)
                    throw new ArgumentException($"Total questions across categories must be between {MIN_QUESTIONS} and {MAX_QUESTIONS}.");

                if (request.TotalQuestions > 0 && request.TotalQuestions != totalQuestions)
                    throw new ArgumentException("Sum of category question counts must equal TotalQuestions.");

                if (request.EasyPercentage < 0 || request.MediumPercentage < 0 || request.HardPercentage < 0 ||
                    request.EasyPercentage + request.MediumPercentage + request.HardPercentage != 100)
                {
                    throw new ArgumentException("Easy, Medium, and Hard difficulty percentages must be non-negative and add up to 100%.");
                }

                easyPct = request.EasyPercentage;
                mediumPct = request.MediumPercentage;
                hardPct = request.HardPercentage;
                (easyCount, mediumCount, hardCount) = DifficultyAllocationHelper.AllocateCounts(
                    totalQuestions, easyPct, mediumPct, hardPct);

                // Validate per-category question availability against effective tenant pool (custom/overridden + un-overridden GLOBAL)
                var availableByCategory = await _context.GetEffectiveQuestions()
                    .Where(q => q.Status && (request.Topics.Contains(q.SubTopic) || request.Topics.Contains(q.Category)))
                    .GroupBy(q => q.Category)
                    .Select(g => new { Category = g.Key, Count = g.Count() })
                    .ToListAsync();

                var availLookup = availableByCategory.ToDictionary(
                    x => x.Category ?? string.Empty,
                    x => x.Count,
                    StringComparer.OrdinalIgnoreCase);

                foreach (var kv in normalizedCounts)
                {
                    availLookup.TryGetValue(kv.Key, out var availableInCat);
                    if (availableInCat < kv.Value)
                    {
                        throw new InvalidOperationException(
                            $"Category '{kv.Key}' only has {availableInCat} active question(s) in the selected topics, but {kv.Value} were requested.");
                    }
                }

                categoryCountsJson = JsonSerializer.Serialize(normalizedCounts);
            }
            else
            {
                if (request.TotalQuestions < MIN_QUESTIONS || request.TotalQuestions > MAX_QUESTIONS)
                    throw new ArgumentException("Total questions must be between " + MIN_QUESTIONS + " and " + MAX_QUESTIONS + ".");

                if (request.EasyCount + request.MediumCount + request.HardCount != request.TotalQuestions)
                    throw new ArgumentException("Sum of difficulty counts must equal TotalQuestions.");

                totalQuestions = request.TotalQuestions;
                easyCount = request.EasyCount;
                mediumCount = request.MediumCount;
                hardCount = request.HardCount;

                // Availability sanity check so admin cannot save an impossible configuration
                var availableCount = await _context.GetEffectiveQuestions()
                    .CountAsync(q => q.Status && (request.Topics.Contains(q.SubTopic) || request.Topics.Contains(q.Category)));

                if (availableCount == 0)
                    throw new InvalidOperationException("There are zero questions available in your bank for the selected topics!");
            }

            int timeLimit = request.TimeLimitMinutes;
            if (timeLimit < TestConfigurationConstants.MinTimeLimitMinutes || timeLimit > TestConfigurationConstants.MaxTimeLimitMinutes)
            {
                timeLimit = TestConfigurationConstants.DefaultTimeLimitMinutes;
            }

            var tenantId = _tenantService.GetRequiredTenantId();

            var topicsJson = JsonSerializer.Serialize(request.Topics);
            var maxWarnings = request.MaxWarnings < TestConfigurationConstants.MinMaxWarnings
                ? TestConfigurationConstants.DefaultMaxWarnings
                : request.MaxWarnings;

            // Lazy workflow: store ONLY the lightweight TestConfiguration per candidate.
            // Actual Test and TestQuestions are generated on-demand when the candidate starts the test.
            foreach (var candidateId in request.CandidateUserIds)
            {
                var candidate = await _context.CandidateProfiles
                    .FirstOrDefaultAsync(c => c.UserId == candidateId);
                if (candidate == null)
                    throw new UnauthorizedAccessException("One or more selected candidates do not belong to your organization.");

                var config = new TestConfiguration
                {
                    Id = Guid.NewGuid(),
                    TenantId = candidate.TenantId,
                    CandidateUserId = candidateId,
                    CreatedByAdminUserId = adminUserId,
                    CreatedAt = DateTime.UtcNow,
                    TotalQuestions = totalQuestions,
                    EasyCount = easyCount,
                    MediumCount = mediumCount,
                    HardCount = hardCount,
                    CategoryCountsJson = categoryCountsJson,
                    EasyPercentage = easyPct,
                    MediumPercentage = mediumPct,
                    HardPercentage = hardPct,
                    TopicsJson = topicsJson,
                    TimeLimitMinutes = timeLimit,
                    NegativeMarkingEnabled = request.NegativeMarkingEnabled,
                    ShuffleQuestions = request.ShuffleQuestions,
                    ShuffleOptions = request.ShuffleOptions,
                    EnableIntegrityChecks = request.EnableIntegrityChecks,
                    DetectTabSwitch = request.DetectTabSwitch,
                    BlockCopyPaste = request.BlockCopyPaste,
                    RequireFullscreen = request.RequireFullscreen,
                    MaxWarnings = maxWarnings,
                    GeneratedTestId = null
                };

                _context.TestConfigurations.Add(config);
            }

            await _context.SaveChangesAsync();
            return $"Successfully configured tests for {request.CandidateUserIds.Count} candidate(s). Tests will be generated when students start.";
        }

        public async Task<Guid> StartTestFromConfigurationAsync(Guid configId, Guid candidateUserId)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var config = await _context.TestConfigurations
                    .Include(tc => tc.Owner)
                    .FirstOrDefaultAsync(tc => tc.Id == configId && tc.CandidateUserId == candidateUserId);

                if (config == null)
                    throw new ArgumentException("Test configuration not found or not assigned to this candidate.");

                // Strict 1:1 guard: if already started, return the existing test without generating a duplicate
                if (config.GeneratedTestId.HasValue)
                {
                    await transaction.CommitAsync();
                    return config.GeneratedTestId.Value;
                }

                var topics = new List<string>();
                if (!string.IsNullOrWhiteSpace(config.TopicsJson))
                {
                    try
                    {
                        topics = JsonSerializer.Deserialize<List<string>>(config.TopicsJson) ?? new List<string>();
                    }
                    catch { }
                }

                Dictionary<string, int>? categoryCounts = null;
                if (!string.IsNullOrWhiteSpace(config.CategoryCountsJson))
                {
                    try
                    {
                        categoryCounts = JsonSerializer.Deserialize<Dictionary<string, int>>(config.CategoryCountsJson);
                    }
                    catch { }
                }

                var allAvailableQuestions = await _context.GetEffectiveQuestions()
                    .Include(q => q.Options)
                    .Where(q => q.Status && (topics.Contains(q.SubTopic) || topics.Contains(q.Category)))
                    .ToListAsync();

                var seenQuestionIds = await _context.TestQuestions
                    .Where(tq => tq.Test.UserId == candidateUserId)
                    .Select(tq => tq.QuestionId)
                    .ToListAsync();

                var seenSet = new HashSet<Guid>(seenQuestionIds);
                var rng = new Random();

                List<Question> selectedQuestions;
                string questionsPerTopicMetadata;

                if (categoryCounts != null && categoryCounts.Any(kv => kv.Value > 0))
                {
                    selectedQuestions = SelectQuestionsByCategoryAndDifficulty(
                        allAvailableQuestions,
                        categoryCounts,
                        config.EasyCount,
                        config.MediumCount,
                        config.HardCount,
                        seenSet,
                        rng);

                    if (!selectedQuestions.Any())
                        throw new InvalidOperationException("There are zero active questions available in the database for the configured topics and categories.");

                    questionsPerTopicMetadata = config.CategoryCountsJson;
                }
                else
                {
                    var easyAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Easy).ToList();
                    var mediumAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Medium).ToList();
                    var hardAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Hard).ToList();

                    var actualEasyTarget = Math.Min(config.EasyCount, easyAvailable.Count);
                    var actualMediumTarget = Math.Min(config.MediumCount, mediumAvailable.Count);
                    var actualHardTarget = Math.Min(config.HardCount, hardAvailable.Count);

                    if (actualEasyTarget == 0 && actualMediumTarget == 0 && actualHardTarget == 0)
                        throw new InvalidOperationException("There are zero active questions available in the database for the configured topics.");

                    var pickedIds = new HashSet<Guid>();
                    selectedQuestions = new List<Question>();
                    selectedQuestions.AddRange(PickFromPool(easyAvailable, actualEasyTarget, seenSet, pickedIds, rng));
                    selectedQuestions.AddRange(PickFromPool(mediumAvailable, actualMediumTarget, seenSet, pickedIds, rng));
                    selectedQuestions.AddRange(PickFromPool(hardAvailable, actualHardTarget, seenSet, pickedIds, rng));
                    questionsPerTopicMetadata = "auto";
                }

                var actualEasyCount = selectedQuestions.Count(q => q.Difficulty == Difficulty.Easy);
                var actualMediumCount = selectedQuestions.Count(q => q.Difficulty == Difficulty.Medium);
                var actualHardCount = selectedQuestions.Count(q => q.Difficulty == Difficulty.Hard);

                var nowUtc = DateTime.UtcNow;

                // Deterministic question order
                List<Guid> qOrder = config.ShuffleQuestions
                    ? selectedQuestions.Select(q => q.Id).OrderBy(_ => rng.Next()).ToList()
                    : selectedQuestions.Select(q => q.Id).ToList();

                // Deterministic option orders
                var optionOrdersJson = BuildOptionOrdersJson(selectedQuestions, config.ShuffleOptions, rng);

                var candidate = config.Owner ?? await _context.CandidateProfiles
                    .FirstOrDefaultAsync(c => c.UserId == candidateUserId);
                if (candidate == null) throw new ArgumentException("Candidate profile not found.");

                var newTest = new Test
                {
                    Id = Guid.NewGuid(),
                    TenantId = config.TenantId,
                    UserId = candidateUserId,
                    Owner = candidate,
                    CreatedByAdminUserId = config.CreatedByAdminUserId,
                    TestConfigurationId = config.Id,
                    CreatedAt = nowUtc,
                    StartedAt = nowUtc,
                    DeadlineUtc = nowUtc.AddMinutes(config.TimeLimitMinutes),
                    NumberOfQuestions = selectedQuestions.Count,
                    Status = TestStatus.InProgress,
                    NegativeMarkingEnabled = config.NegativeMarkingEnabled,
                    ShuffleQuestions = config.ShuffleQuestions,
                    ShuffleOptions = config.ShuffleOptions,
                    EnableIntegrityChecks = config.EnableIntegrityChecks,
                    DetectTabSwitch = config.DetectTabSwitch,
                    BlockCopyPaste = config.BlockCopyPaste,
                    RequireFullscreen = config.RequireFullscreen,
                    MaxWarnings = config.MaxWarnings,
                    WarningCount = 0,
                    IntegrityDisqualified = false,
                    SubmissionReason = "Manual",
                    TimeLimitMinutes = config.TimeLimitMinutes,
                    TopicsIncluded = config.TopicsJson,
                    QuestionsPerTopic = questionsPerTopicMetadata,
                    DifficultyDistribution = $"E:{actualEasyCount},M:{actualMediumCount},H:{actualHardCount}",
                    QuestionOrderJson = JsonSerializer.Serialize(qOrder),
                    OptionOrdersJson = optionOrdersJson
                };

                _context.Tests.Add(newTest);

                int displayOrder = 1;
                foreach (var q in selectedQuestions)
                {
                    _context.TestQuestions.Add(new TestQuestion
                    {
                        Id = Guid.NewGuid(),
                        TenantId = config.TenantId,
                        TestId = newTest.Id,
                        QuestionId = q.Id,
                        DisplayOrder = displayOrder++
                    });
                }

                // Mark configuration permanently linked to this generated test (strict 1:1)
                config.GeneratedTestId = newTest.Id;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return newTest.Id;
            });
        }

        private static List<Question> PickFromPool(
            List<Question> pool,
            int count,
            HashSet<Guid> seenSet,
            HashSet<Guid> pickedIds,
            Random rng)
        {
            var selected = new List<Question>();
            if (count <= 0) return selected;

            var unseen = pool.Where(q => !pickedIds.Contains(q.Id) && !seenSet.Contains(q.Id)).ToList();
            var seen = pool.Where(q => !pickedIds.Contains(q.Id) && seenSet.Contains(q.Id)).ToList();

            while (selected.Count < count && unseen.Any())
            {
                var idx = rng.Next(unseen.Count);
                var chosen = unseen[idx];
                selected.Add(chosen);
                pickedIds.Add(chosen.Id);
                unseen.RemoveAt(idx);
            }

            while (selected.Count < count && seen.Any())
            {
                var idx = rng.Next(seen.Count);
                var chosen = seen[idx];
                selected.Add(chosen);
                pickedIds.Add(chosen.Id);
                seen.RemoveAt(idx);
            }

            return selected;
        }

        /// <summary>
        /// Selects exact per-category question quotas while matching global difficulty targets derived from admin percentages.
        /// Processes tighter category pools first and backfills any local difficulty shortage within the same category.
        /// </summary>
        private static List<Question> SelectQuestionsByCategoryAndDifficulty(
            List<Question> allAvailableQuestions,
            Dictionary<string, int> categoryCounts,
            int targetEasy,
            int targetMedium,
            int targetHard,
            HashSet<Guid> seenSet,
            Random rng)
        {
            var pickedIds = new HashSet<Guid>();
            var selected = new List<Question>();

            int remEasy = Math.Max(0, targetEasy);
            int remMedium = Math.Max(0, targetMedium);
            int remHard = Math.Max(0, targetHard);

            var poolByCategory = allAvailableQuestions
                .GroupBy(q => q.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var orderedEntries = categoryCounts
                .Where(kv => kv.Value > 0)
                .OrderBy(kv =>
                {
                    poolByCategory.TryGetValue(kv.Key, out var p);
                    return (p?.Count ?? 0) - kv.Value;
                })
                .ToList();

            foreach (var entry in orderedEntries)
            {
                if (!poolByCategory.TryGetValue(entry.Key, out var catPool) || !catPool.Any())
                    continue;

                int catQuota = Math.Min(entry.Value, catPool.Count);
                var (catEasyTarget, catMedTarget, catHardTarget) =
                    DifficultyAllocationHelper.AllocateCounts(catQuota, remEasy, remMedium, remHard);

                var catPicked = new List<Question>();

                var ePicked = PickFromPool(catPool.Where(q => q.Difficulty == Difficulty.Easy).ToList(), catEasyTarget, seenSet, pickedIds, rng);
                catPicked.AddRange(ePicked);
                remEasy = Math.Max(0, remEasy - ePicked.Count);

                var mPicked = PickFromPool(catPool.Where(q => q.Difficulty == Difficulty.Medium).ToList(), catMedTarget, seenSet, pickedIds, rng);
                catPicked.AddRange(mPicked);
                remMedium = Math.Max(0, remMedium - mPicked.Count);

                var hPicked = PickFromPool(catPool.Where(q => q.Difficulty == Difficulty.Hard).ToList(), catHardTarget, seenSet, pickedIds, rng);
                catPicked.AddRange(hPicked);
                remHard = Math.Max(0, remHard - hPicked.Count);

                // Backfill within the same category if a particular difficulty was short, prioritizing remaining difficulty needs
                int shortfall = catQuota - catPicked.Count;
                if (shortfall > 0)
                {
                    var remByNeed = new[]
                    {
                        (Diff: Difficulty.Easy, Need: remEasy),
                        (Diff: Difficulty.Medium, Need: remMedium),
                        (Diff: Difficulty.Hard, Need: remHard)
                    }
                    .OrderByDescending(x => x.Need)
                    .ToList();

                    foreach (var tier in remByNeed)
                    {
                        if (shortfall <= 0) break;
                        var extra = PickFromPool(catPool.Where(q => q.Difficulty == tier.Diff).ToList(), shortfall, seenSet, pickedIds, rng);
                        catPicked.AddRange(extra);
                        shortfall -= extra.Count;
                        if (tier.Diff == Difficulty.Easy) remEasy = Math.Max(0, remEasy - extra.Count);
                        else if (tier.Diff == Difficulty.Medium) remMedium = Math.Max(0, remMedium - extra.Count);
                        else remHard = Math.Max(0, remHard - extra.Count);
                    }
                }

                selected.AddRange(catPicked);
            }

            return selected;
        }

        private static string BuildOptionOrdersJson(List<Question> questions, bool shuffleOptions, Random rng)
        {
            var optionOrders = new Dictionary<Guid, List<Guid>>();
            foreach (var q in questions)
            {
                var opts = q.Options.OrderBy(o => o.DisplayOrder).ToList();

                if (!shuffleOptions || q.LockOptionOrder)
                {
                    optionOrders[q.Id] = opts.Select(o => o.Id).ToList();
                    continue;
                }

                // True/False or Yes/No bypass: keep True/Yes first, False/No second
                if (opts.Count == 2)
                {
                    var texts = opts.Select(o => o.OptionText.Trim().ToLowerInvariant()).ToList();
                    if ((texts.Contains("true") && texts.Contains("false")) ||
                        (texts.Contains("yes") && texts.Contains("no")))
                    {
                        var orderedBypass = opts.OrderByDescending(o =>
                            o.OptionText.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) ||
                            o.OptionText.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase)).Select(o => o.Id).ToList();
                        optionOrders[q.Id] = orderedBypass;
                        continue;
                    }
                }

                // Anchoring logic for "All of the above", "None of the above", etc.
                bool IsAnchored(string text) =>
                    text.Trim().StartsWith("All of the above", StringComparison.OrdinalIgnoreCase) ||
                    text.Trim().StartsWith("None of the above", StringComparison.OrdinalIgnoreCase) ||
                    text.Trim().StartsWith("All of these", StringComparison.OrdinalIgnoreCase) ||
                    text.Trim().StartsWith("None of these", StringComparison.OrdinalIgnoreCase);

                var normalOpts = opts.Where(o => !IsAnchored(o.OptionText)).OrderBy(_ => rng.Next()).ToList();
                var anchoredOpts = opts.Where(o => IsAnchored(o.OptionText)).OrderBy(o => o.DisplayOrder).ToList();
                optionOrders[q.Id] = normalOpts.Concat(anchoredOpts).Select(o => o.Id).ToList();
            }

            return JsonSerializer.Serialize(optionOrders);
        }

        public async Task<TestResponseDto> GetTestForCandidateAsync(Guid testId, Guid candidateUserId)
        {
            var test = await _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                        .ThenInclude(q => q.Options)
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null) throw new ArgumentException("Test not found.");

            // Lazy check if expired while candidate was away
            if (await EnsureTestExpiryHandledAsync(test))
            {
                throw new InvalidOperationException("This assessment has expired and was automatically submitted.");
            }

            // On initial candidate start: snapshot start time & deadline, and generate deterministic shuffle layout
            if (test.Status == TestStatus.Assigned)
            {
                test.Status = TestStatus.InProgress;
                test.StartedAt = DateTime.UtcNow;
                test.DeadlineUtc = test.StartedAt.Value.AddMinutes(test.TimeLimitMinutes);

                var rng = new Random();

                // 1. Shuffling Questions
                var allQuestions = test.AssignedQuestions.OrderBy(tq => tq.DisplayOrder).ToList();
                List<Guid> qOrder;
                if (test.ShuffleQuestions)
                {
                    qOrder = allQuestions.Select(tq => tq.QuestionId).OrderBy(_ => rng.Next()).ToList();
                }
                else
                {
                    qOrder = allQuestions.Select(tq => tq.QuestionId).ToList();
                }
                test.QuestionOrderJson = JsonSerializer.Serialize(qOrder);

                // 2. Shuffling Options
                var optionOrders = new Dictionary<Guid, List<Guid>>();
                foreach (var tq in allQuestions)
                {
                    var q = tq.Question;
                    var opts = q.Options.OrderBy(o => o.DisplayOrder).ToList();

                    if (!test.ShuffleOptions || q.LockOptionOrder)
                    {
                        optionOrders[q.Id] = opts.Select(o => o.Id).ToList();
                        continue;
                    }

                    // True/False or Yes/No bypass: keep True/Yes first, False/No second
                    if (opts.Count == 2)
                    {
                        var texts = opts.Select(o => o.OptionText.Trim().ToLowerInvariant()).ToList();
                        if ((texts.Contains("true") && texts.Contains("false")) ||
                            (texts.Contains("yes") && texts.Contains("no")))
                        {
                            var orderedBypass = opts.OrderByDescending(o => 
                                o.OptionText.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                o.OptionText.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase)).Select(o => o.Id).ToList();
                            optionOrders[q.Id] = orderedBypass;
                            continue;
                        }
                    }

                    // Anchoring logic for "All of the above", "None of the above", etc.
                    bool IsAnchored(string text) =>
                        text.Trim().StartsWith("All of the above", StringComparison.OrdinalIgnoreCase) ||
                        text.Trim().StartsWith("None of the above", StringComparison.OrdinalIgnoreCase) ||
                        text.Trim().StartsWith("All of these", StringComparison.OrdinalIgnoreCase) ||
                        text.Trim().StartsWith("None of these", StringComparison.OrdinalIgnoreCase);

                    var normalOpts = opts.Where(o => !IsAnchored(o.OptionText)).OrderBy(_ => rng.Next()).ToList();
                    var anchoredOpts = opts.Where(o => IsAnchored(o.OptionText)).OrderBy(o => o.DisplayOrder).ToList();
                    var finalOptIds = normalOpts.Concat(anchoredOpts).Select(o => o.Id).ToList();

                    optionOrders[q.Id] = finalOptIds;
                }
                test.OptionOrdersJson = JsonSerializer.Serialize(optionOrders);

                await _context.SaveChangesAsync();
            }

            int remainingSeconds = 0;
            if (test.DeadlineUtc.HasValue)
            {
                var diff = (int)(test.DeadlineUtc.Value - DateTime.UtcNow).TotalSeconds;
                remainingSeconds = Math.Max(0, diff);
            }
            else
            {
                remainingSeconds = test.TimeLimitMinutes * 60;
            }

            Dictionary<Guid, Guid> savedAnswers = new();
            if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    savedAnswers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }

            List<Guid> flaggedQuestionIds = new();
            if (!string.IsNullOrEmpty(test.FlaggedQuestionIdsJson))
            {
                try
                {
                    flaggedQuestionIds = JsonSerializer.Deserialize<List<Guid>>(test.FlaggedQuestionIdsJson) ?? new();
                }
                catch { }
            }

            // Parse question order
            List<Guid>? activeQuestionOrder = null;
            if (!string.IsNullOrEmpty(test.QuestionOrderJson))
            {
                try
                {
                    activeQuestionOrder = JsonSerializer.Deserialize<List<Guid>>(test.QuestionOrderJson);
                }
                catch { }
            }

            var orderedAssignedQuestions = test.AssignedQuestions.ToList();
            if (activeQuestionOrder != null && activeQuestionOrder.Any())
            {
                var qOrderMap = activeQuestionOrder.Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
                orderedAssignedQuestions = orderedAssignedQuestions
                    .OrderBy(tq => qOrderMap.ContainsKey(tq.QuestionId) ? qOrderMap[tq.QuestionId] : int.MaxValue)
                    .ThenBy(tq => tq.DisplayOrder)
                    .ToList();
            }
            else
            {
                orderedAssignedQuestions = orderedAssignedQuestions.OrderBy(tq => tq.DisplayOrder).ToList();
            }

            // Parse option order
            Dictionary<Guid, List<Guid>>? activeOptionOrders = null;
            if (!string.IsNullOrEmpty(test.OptionOrdersJson))
            {
                try
                {
                    activeOptionOrders = JsonSerializer.Deserialize<Dictionary<Guid, List<Guid>>>(test.OptionOrdersJson);
                }
                catch { }
            }

            int candidateDisplayOrder = 1;
            var testQuestionDtos = new List<TestQuestionDto>();
            foreach (var tq in orderedAssignedQuestions)
            {
                var q = tq.Question;
                if (q == null) continue;
                var opts = q.Options.ToList();

                if (activeOptionOrders != null && activeOptionOrders.TryGetValue(q.Id, out var customOptOrder) && customOptOrder.Any())
                {
                    var optOrderMap = customOptOrder.Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
                    opts = opts
                        .OrderBy(o => optOrderMap.ContainsKey(o.Id) ? optOrderMap[o.Id] : int.MaxValue)
                        .ThenBy(o => o.DisplayOrder)
                        .ToList();
                }
                else
                {
                    opts = opts.OrderBy(o => o.DisplayOrder).ToList();
                }

                int optDisplayOrder = 1;
                var optDtos = opts.Select(o => new QuestionOptionDto
                {
                    Id = o.Id,
                    OptionText = o.OptionText,
                    ImageUrl = string.IsNullOrWhiteSpace(o.ImageUrl) ? null : _mediaUrlService.SignUrl(o.ImageUrl),
                    DisplayOrder = optDisplayOrder++
                }).ToList();

                testQuestionDtos.Add(new TestQuestionDto
                {
                    QuestionId = tq.QuestionId,
                    QuestionText = q.QuestionText,
                    ImageUrls = _mediaUrlService.SignUrls(q.ImageUrls),
                    Difficulty = q.Difficulty.ToString(),
                    DisplayOrder = candidateDisplayOrder++,
                    Options = optDtos
                });
            }

            var testTopicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, new[] { test.Id });

            return new TestResponseDto
            {
                Id = test.Id,
                UserId = test.UserId,
                NumberOfQuestions = test.NumberOfQuestions,
                Status = test.Status.ToString(),
                Topics = TopicDisplayHelper.ResolveTopicsJson(testTopicLookup, test.Id, test.QuestionsPerTopic, test.TopicsIncluded),
                NegativeMarkingEnabled = test.NegativeMarkingEnabled,
                TimeLimitMinutes = test.TimeLimitMinutes,
                StartedAt = test.StartedAt,
                DeadlineUtc = test.DeadlineUtc,
                ServerTimeUtc = DateTime.UtcNow,
                RemainingSeconds = remainingSeconds,
                EnableIntegrityChecks = test.EnableIntegrityChecks,
                DetectTabSwitch = test.DetectTabSwitch,
                BlockCopyPaste = test.BlockCopyPaste,
                RequireFullscreen = test.RequireFullscreen,
                MaxWarnings = test.MaxWarnings,
                WarningCount = test.WarningCount,
                IntegrityDisqualified = test.IntegrityDisqualified,
                SavedAnswers = savedAnswers,
                FlaggedQuestionIds = flaggedQuestionIds,
                Questions = testQuestionDtos
            };
        }

        public async Task<List<TestResponseDto>> GetAssignedTestsAsync(Guid candidateUserId)
        {
            var tests = await _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                .Where(t => t.UserId == candidateUserId && t.Status != TestStatus.Completed)
                .OrderByDescending(t => t.StartedAt ?? t.CreatedAt)
                .ToListAsync();

            var activeTests = new List<Test>();
            foreach (var t in tests)
            {
                if (await EnsureTestExpiryHandledAsync(t))
                {
                    continue; // Skip finalized expired tests from pending list
                }
                activeTests.Add(t);
            }

            // Also include unstarted TestConfigurations (lazy tests not yet generated)
            var pendingConfigs = await _context.TestConfigurations
                .Where(tc => tc.CandidateUserId == candidateUserId && tc.GeneratedTestId == null)
                .OrderByDescending(tc => tc.CreatedAt)
                .ToListAsync();

            var topicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, activeTests.Select(t => t.Id));

            var results = activeTests.Select(t => new TestResponseDto
            {
                Id = t.Id,
                UserId = t.UserId,
                IsConfiguration = false,
                NumberOfQuestions = t.NumberOfQuestions,
                Status = t.Status.ToString(),
                NegativeMarkingEnabled = t.NegativeMarkingEnabled,
                TimeLimitMinutes = t.TimeLimitMinutes,
                StartedAt = t.StartedAt,
                DeadlineUtc = t.DeadlineUtc,
                EnableIntegrityChecks = t.EnableIntegrityChecks,
                Topics = TopicDisplayHelper.ResolveTopicsJson(topicLookup, t.Id, t.QuestionsPerTopic, t.TopicsIncluded)
            }).ToList();

            results.AddRange(pendingConfigs.Select(tc => new TestResponseDto
            {
                Id = tc.Id,
                UserId = tc.CandidateUserId,
                IsConfiguration = true,
                NumberOfQuestions = tc.TotalQuestions,
                Status = "Assigned",
                NegativeMarkingEnabled = tc.NegativeMarkingEnabled,
                TimeLimitMinutes = tc.TimeLimitMinutes,
                EnableIntegrityChecks = tc.EnableIntegrityChecks,
                Topics = TopicDisplayHelper.ResolveTopicsJson(topicLookup, null, tc.CategoryCountsJson, tc.TopicsJson)
            }));

            return results;
        }

        public async Task SaveProgressAnswerAsync(Guid testId, Guid candidateUserId, SaveAnswerRequestDto request)
        {
            var test = await _context.Tests
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null || test.Status != TestStatus.InProgress) return;

            // Reject autosave if past hard deadline
            if (test.DeadlineUtc.HasValue && 
                DateTime.UtcNow > test.DeadlineUtc.Value.AddSeconds(TestConfigurationConstants.SubmissionGracePeriodSeconds))
            {
                return;
            }

            var dict = new Dictionary<Guid, Guid>();
            if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    dict = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }

            if (request.SelectedOptionId.HasValue && request.SelectedOptionId.Value != Guid.Empty)
            {
                dict[request.QuestionId] = request.SelectedOptionId.Value;
            }
            else
            {
                dict.Remove(request.QuestionId);
            }

            test.CurrentAnswersJson = JsonSerializer.Serialize(dict);
            await _context.SaveChangesAsync();
        }

        public async Task ToggleQuestionFlagAsync(Guid testId, Guid candidateUserId, ToggleFlagRequestDto request)
        {
            var test = await _context.Tests
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null || test.Status != TestStatus.InProgress) return;

            var flags = new HashSet<Guid>();
            if (!string.IsNullOrEmpty(test.FlaggedQuestionIdsJson))
            {
                try
                {
                    var list = JsonSerializer.Deserialize<List<Guid>>(test.FlaggedQuestionIdsJson);
                    if (list != null) flags = new HashSet<Guid>(list);
                }
                catch { }
            }

            if (request.IsFlagged)
            {
                flags.Add(request.QuestionId);
            }
            else
            {
                flags.Remove(request.QuestionId);
            }

            test.FlaggedQuestionIdsJson = JsonSerializer.Serialize(flags.ToList());
            await _context.SaveChangesAsync();
        }

        public async Task ReorderQuestionsAsync(Guid testId, Guid candidateUserId, ReorderQuestionsRequestDto request)
        {
            var test = await _context.Tests
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null || test.Status != TestStatus.InProgress) return;

            if (request.QuestionIds != null && request.QuestionIds.Any())
            {
                test.QuestionOrderJson = JsonSerializer.Serialize(request.QuestionIds);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<TestResultDto> SubmitTestAsync(Guid testId, Guid candidateUserId, SubmitTestRequestDto request)
        {
            var test = await _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null) throw new ArgumentException("Test not found.");

            // Idempotent return: If already completed, gracefully return previously computed results
            if (test.Status == TestStatus.Completed)
            {
                int correct = 0;
                int incorrect = 0;
                if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
                {
                    try
                    {
                        var savedAnswers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson);
                        if (savedAnswers != null)
                        {
                            foreach (var tq in test.AssignedQuestions)
                            {
                                if (tq.Question == null) continue;
                                if (savedAnswers.TryGetValue(tq.QuestionId, out var selOpt))
                                {
                                    if (selOpt == tq.Question.CorrectAnswerId) correct++;
                                    else incorrect++;
                                }
                            }
                        }
                    }
                    catch { }
                }
                else
                {
                    correct = (int)Math.Floor(test.OverallScore ?? 0m);
                }

                var profileExisting = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == candidateUserId);
                return new TestResultDto
                {
                    TotalQuestions = test.NumberOfQuestions,
                    CorrectAnswers = correct,
                    IncorrectAnswers = incorrect,
                    FinalScore = test.OverallScore ?? 0m,
                    Percentage = test.PercentageScore ?? 0m,
                    PointsEarned = correct * 1,
                    NewLevel = profileExisting?.Level.ToString() ?? "Beginner",
                    IsAutoSubmitted = test.IsAutoSubmitted,
                    SubmissionReason = test.SubmissionReason ?? (test.IsAutoSubmitted ? "TimerExpiry" : "Manual"),
                    IntegrityDisqualified = test.IntegrityDisqualified,
                    WarningCount = test.WarningCount,
                    TimeLimitMinutes = test.TimeLimitMinutes
                };
            }

            // Fallback to saved answers if client submitted empty dictionary
            var finalAnswers = request.Answers;
            if ((finalAnswers == null || finalAnswers.Count == 0) && !string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    finalAnswers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }
            finalAnswers ??= new Dictionary<Guid, Guid>();

            // Check hard deadline enforcement with grace period
            bool isTimeout = request.IsAutoSubmitted;
            if (test.DeadlineUtc.HasValue &&
                DateTime.UtcNow > test.DeadlineUtc.Value.AddSeconds(TestConfigurationConstants.SubmissionGracePeriodSeconds))
            {
                isTimeout = true;
            }

            int correctAnswers = 0;
            int incorrectAnswers = 0;

            foreach (var tq in test.AssignedQuestions)
            {
                if (tq.Question == null) continue;
                if (finalAnswers.TryGetValue(tq.QuestionId, out var selectedOptionId))
                {
                    if (selectedOptionId == tq.Question.CorrectAnswerId) correctAnswers++;
                    else incorrectAnswers++;
                }
            }

            decimal score = correctAnswers;
            if (test.NegativeMarkingEnabled) score -= (incorrectAnswers * 0.25m);
            if (score < 0) score = 0;

            decimal percentage = test.NumberOfQuestions > 0 ? (score / test.NumberOfQuestions) * 100m : 0m;

            test.OverallScore = score;
            test.PercentageScore = percentage;
            test.ElapsedTime = test.StartedAt.HasValue ? (DateTime.UtcNow - test.StartedAt.Value) : request.TimeTaken;
            test.Status = TestStatus.Completed;
            test.CompletedAt = DateTime.UtcNow;
            test.IsAutoSubmitted = isTimeout;

            string submissionReason = "Manual";
            if (!string.IsNullOrEmpty(request.SubmissionReason))
            {
                submissionReason = request.SubmissionReason;
            }
            else if (isTimeout)
            {
                submissionReason = "TimerExpiry";
            }
            test.SubmissionReason = submissionReason;
            test.CurrentAnswersJson = JsonSerializer.Serialize(finalAnswers);

            int pointsEarned = correctAnswers * 1;
            var profile = await UpdateCandidateProfileStatsAsync(candidateUserId, test.Id, pointsEarned, percentage);

            await _context.SaveChangesAsync();

            return new TestResultDto
            {
                TotalQuestions = test.NumberOfQuestions,
                CorrectAnswers = correctAnswers,
                IncorrectAnswers = incorrectAnswers,
                FinalScore = score,
                Percentage = percentage,
                PointsEarned = pointsEarned,
                NewLevel = profile?.Level.ToString() ?? "Beginner",
                IsAutoSubmitted = isTimeout,
                SubmissionReason = test.SubmissionReason,
                IntegrityDisqualified = test.IntegrityDisqualified,
                WarningCount = test.WarningCount,
                TimeLimitMinutes = test.TimeLimitMinutes
            };
        }

        private async Task<bool> EnsureTestExpiryHandledAsync(Test test)
        {
            if (test.Status != TestStatus.InProgress || !test.StartedAt.HasValue || !test.DeadlineUtc.HasValue)
            {
                return false;
            }

            var hardDeadline = test.DeadlineUtc.Value.AddSeconds(TestConfigurationConstants.SubmissionGracePeriodSeconds);
            if (DateTime.UtcNow <= hardDeadline)
            {
                return false;
            }

            // Test has expired without candidate manual submission: grade CurrentAnswersJson
            var savedAnswers = new Dictionary<Guid, Guid>();
            if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    savedAnswers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }

            int correctAnswers = 0;
            int incorrectAnswers = 0;

            foreach (var tq in test.AssignedQuestions)
            {
                if (tq.Question == null) continue;
                if (savedAnswers.TryGetValue(tq.QuestionId, out var selectedOptionId))
                {
                    if (selectedOptionId == tq.Question.CorrectAnswerId) correctAnswers++;
                    else incorrectAnswers++;
                }
            }

            decimal score = correctAnswers;
            if (test.NegativeMarkingEnabled) score -= (incorrectAnswers * 0.25m);
            if (score < 0) score = 0;

            decimal percentage = test.NumberOfQuestions > 0 ? (score / test.NumberOfQuestions) * 100m : 0m;

            test.OverallScore = score;
            test.PercentageScore = percentage;
            test.ElapsedTime = TimeSpan.FromMinutes(test.TimeLimitMinutes);
            test.Status = TestStatus.Completed;
            test.CompletedAt = test.DeadlineUtc.Value;
            test.IsAutoSubmitted = true;
            test.SubmissionReason = "TimerExpiry";

            int pointsEarned = correctAnswers * 1;
            await UpdateCandidateProfileStatsAsync(test.UserId, test.Id, pointsEarned, percentage);

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<TestReviewDto> GetTestReviewAsync(Guid testId, Guid candidateUserId, bool isAdmin = false)
        {
            var query = _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                        .ThenInclude(q => q.Options)
                .Include(t => t.IntegrityEvents)
                .AsQueryable();

            // TenantAdmin reviews only within active tenant scope; Candidates review only their own attempts
            var test = isAdmin
                ? await query.FirstOrDefaultAsync(t => t.Id == testId)
                : await query.FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null) throw new ArgumentException("Test not found or access denied.");

            if (test.Status != TestStatus.Completed)
            {
                // If attempt expired, finalize it lazily
                if (!await EnsureTestExpiryHandledAsync(test))
                {
                    throw new InvalidOperationException("Test review is only available after the assessment has been submitted.");
                }
            }

            // 1. Parse submitted / saved answers
            var answers = new Dictionary<Guid, Guid>();
            if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    answers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }

            // 2. Parse flagged question IDs
            var flaggedIds = new HashSet<Guid>();
            if (!string.IsNullOrEmpty(test.FlaggedQuestionIdsJson))
            {
                try
                {
                    var list = JsonSerializer.Deserialize<List<Guid>>(test.FlaggedQuestionIdsJson);
                    if (list != null) flaggedIds = new HashSet<Guid>(list);
                }
                catch { }
            }

            // 3. Parse question order (shuffled / re-sorted or default)
            List<Guid>? questionOrder = null;
            if (!string.IsNullOrEmpty(test.QuestionOrderJson))
            {
                try
                {
                    questionOrder = JsonSerializer.Deserialize<List<Guid>>(test.QuestionOrderJson);
                }
                catch { }
            }

            var assignedQuestions = test.AssignedQuestions.ToList();
            if (questionOrder != null && questionOrder.Any())
            {
                var orderMap = questionOrder.Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
                assignedQuestions = assignedQuestions
                    .OrderBy(tq => orderMap.ContainsKey(tq.QuestionId) ? orderMap[tq.QuestionId] : int.MaxValue)
                    .ThenBy(tq => tq.DisplayOrder)
                    .ToList();
            }
            else
            {
                assignedQuestions = assignedQuestions.OrderBy(tq => tq.DisplayOrder).ToList();
            }

            // 4. Parse option orders
            Dictionary<Guid, List<Guid>>? optionOrders = null;
            if (!string.IsNullOrEmpty(test.OptionOrdersJson))
            {
                try
                {
                    optionOrders = JsonSerializer.Deserialize<Dictionary<Guid, List<Guid>>>(test.OptionOrdersJson);
                }
                catch { }
            }

            int correctCount = 0;
            int incorrectCount = 0;
            int unansweredCount = 0;
            int flaggedCount = 0;
            var reviewQuestions = new List<TestReviewQuestionDto>();

            int displayIndex = 1;
            foreach (var tq in assignedQuestions)
            {
                var q = tq.Question;
                if (q == null) continue;
                bool isFlagged = flaggedIds.Contains(q.Id);
                if (isFlagged) flaggedCount++;

                Guid? selectedOptId = answers.ContainsKey(q.Id) ? answers[q.Id] : (Guid?)null;
                string status = "Unanswered";
                decimal marks = 0.0m;

                if (selectedOptId.HasValue)
                {
                    if (selectedOptId.Value == q.CorrectAnswerId)
                    {
                        status = "Correct";
                        marks = 1.0m;
                        correctCount++;
                    }
                    else
                    {
                        status = "Incorrect";
                        marks = test.NegativeMarkingEnabled ? -0.25m : 0.0m;
                        incorrectCount++;
                    }
                }
                else
                {
                    unansweredCount++;
                }

                // Order options by candidate's stored option order, or default DisplayOrder
                var options = q.Options.ToList();
                if (optionOrders != null && optionOrders.TryGetValue(q.Id, out var customOptOrder) && customOptOrder.Any())
                {
                    var optOrderMap = customOptOrder.Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
                    options = options
                        .OrderBy(o => optOrderMap.ContainsKey(o.Id) ? optOrderMap[o.Id] : int.MaxValue)
                        .ThenBy(o => o.DisplayOrder)
                        .ToList();
                }
                else
                {
                    options = options.OrderBy(o => o.DisplayOrder).ToList();
                }

                int optDisplayOrder = 1;
                var reviewOptions = options.Select(o => new ReviewOptionDto
                {
                    Id = o.Id,
                    OptionText = o.OptionText,
                    ImageUrl = string.IsNullOrWhiteSpace(o.ImageUrl) ? null : _mediaUrlService.SignUrl(o.ImageUrl),
                    DisplayOrder = optDisplayOrder++,
                    IsCorrect = o.Id == q.CorrectAnswerId,
                    IsSelected = selectedOptId.HasValue && selectedOptId.Value == o.Id
                }).ToList();

                reviewQuestions.Add(new TestReviewQuestionDto
                {
                    QuestionId = q.Id,
                    DisplayOrder = displayIndex,
                    QuestionText = q.QuestionText,
                    ImageUrls = _mediaUrlService.SignUrls(q.ImageUrls),
                    Category = q.Category,
                    SubTopic = q.SubTopic,
                    Difficulty = q.Difficulty.ToString(),
                    Explanation = q.Explanation,
                    SelectedOptionId = selectedOptId,
                    CorrectOptionId = q.CorrectAnswerId,
                    Status = status,
                    MarksAwarded = marks,
                    IsFlagged = isFlagged,
                    Options = reviewOptions
                });

                displayIndex++;
            }

            var integritySummary = (test.IntegrityEvents ?? new List<TestIntegrityEvent>())
                .OrderBy(e => e.TimestampUtc)
                .Select(e => new TestIntegrityEventSummaryDto
                {
                    EventType = e.EventType,
                    TimestampUtc = e.TimestampUtc,
                    TimeSpentAwaySeconds = e.TimeSpentAwaySeconds,
                    WarningNumber = e.WarningNumber,
                    Details = e.Details
                })
                .ToList();

            bool answersNotRecorded = string.IsNullOrEmpty(test.CurrentAnswersJson) &&
                                      test.OverallScore.HasValue &&
                                      test.OverallScore.Value > 0;

            decimal calculatedScore = answersNotRecorded
                ? test.OverallScore!.Value
                : Math.Max(0m, correctCount - (test.NegativeMarkingEnabled ? incorrectCount * 0.25m : 0m));

            decimal calculatedPercentage = answersNotRecorded && test.PercentageScore.HasValue
                ? test.PercentageScore.Value
                : (test.NumberOfQuestions > 0 ? (calculatedScore / test.NumberOfQuestions) * 100m : 0m);

            int displayCorrectCount = answersNotRecorded
                ? (int)Math.Floor(test.OverallScore!.Value)
                : correctCount;

            var reviewTopicLookup = await TopicDisplayHelper.LoadTopicLookupAsync(_context, new[] { test.Id });

            return new TestReviewDto
            {
                TestId = test.Id,
                Topics = TopicDisplayHelper.ResolveTopicsJson(reviewTopicLookup, test.Id, test.QuestionsPerTopic, test.TopicsIncluded),
                TotalQuestions = test.NumberOfQuestions,
                CorrectAnswers = displayCorrectCount,
                IncorrectAnswers = incorrectCount,
                UnansweredCount = unansweredCount,
                FlaggedCount = flaggedCount,
                FinalScore = calculatedScore,
                Percentage = calculatedPercentage,
                NegativeMarkingEnabled = test.NegativeMarkingEnabled,
                TimeLimitMinutes = test.TimeLimitMinutes,
                TimeTaken = test.ElapsedTime,
                IsAutoSubmitted = test.IsAutoSubmitted,
                SubmissionReason = test.SubmissionReason ?? (test.IsAutoSubmitted ? "TimerExpiry" : "Manual"),
                EnableIntegrityChecks = test.EnableIntegrityChecks,
                WarningCount = test.WarningCount,
                MaxWarnings = test.MaxWarnings,
                IntegrityDisqualified = test.IntegrityDisqualified,
                CompletedAt = test.CompletedAt,
                AnswersNotRecorded = answersNotRecorded,
                IntegrityEvents = integritySummary,
                Questions = reviewQuestions
            };
        }

        public async Task<IntegrityEventResponseDto> ReportIntegrityEventAsync(Guid testId, Guid candidateUserId, ReportIntegrityEventDto request)
        {
            var test = await _context.Tests
                .Include(t => t.IntegrityEvents)
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null) throw new ArgumentException("Test not found.");

            if (test.Status == TestStatus.Completed)
            {
                return new IntegrityEventResponseDto
                {
                    WarningCount = test.WarningCount,
                    MaxWarnings = test.MaxWarnings,
                    RemainingWarnings = Math.Max(0, test.MaxWarnings - test.WarningCount),
                    IsDisqualified = test.IntegrityDisqualified,
                    Message = "Test already completed."
                };
            }

            if (!test.EnableIntegrityChecks)
            {
                return new IntegrityEventResponseDto
                {
                    WarningCount = 0,
                    MaxWarnings = test.MaxWarnings,
                    RemainingWarnings = test.MaxWarnings,
                    IsDisqualified = false,
                    Message = "Integrity checks not enabled for this test."
                };
            }

            // Events that count as warnings
            bool countsAsWarning = request.EventType == "TabSwitch" || 
                                   request.EventType == "WindowBlur" || 
                                   request.EventType == "FullscreenExit";

            // Server-side Deduplication / Debounce:
            // If the same attempt logged an event within the last 1.5 seconds, do not increment WarningCount again.
            var lastEvent = test.IntegrityEvents
                .OrderByDescending(e => e.TimestampUtc)
                .FirstOrDefault();

            bool isDebounced = false;
            if (lastEvent != null && (DateTime.UtcNow - lastEvent.TimestampUtc).TotalMilliseconds < 1500)
            {
                isDebounced = true;
            }

            if (countsAsWarning && !isDebounced)
            {
                test.WarningCount++;
            }

            var integrityEvent = new TestIntegrityEvent
            {
                Id = Guid.NewGuid(),
                TenantId = test.TenantId,
                TestId = test.Id,
                EventType = request.EventType,
                TimestampUtc = DateTime.UtcNow,
                TimeSpentAwaySeconds = request.TimeSpentAwaySeconds,
                WarningNumber = test.WarningCount,
                Details = request.Details ?? (isDebounced ? "Debounced (within 1.5s)" : null)
            };

            _context.TestIntegrityEvents.Add(integrityEvent);

            bool isDisqualified = false;
            if (test.WarningCount >= test.MaxWarnings)
            {
                test.IntegrityDisqualified = true;
                isDisqualified = true;
                await FinalizeDisqualifiedTestAsync(test);
            }
            else
            {
                await _context.SaveChangesAsync();
            }

            int remaining = Math.Max(0, test.MaxWarnings - test.WarningCount);
            string msg = isDisqualified
                ? "Maximum warnings exceeded. Assessment auto-submitted due to repeated integrity violations."
                : $"Warning recorded. {remaining} warning(s) remaining.";

            return new IntegrityEventResponseDto
            {
                WarningCount = test.WarningCount,
                MaxWarnings = test.MaxWarnings,
                RemainingWarnings = remaining,
                IsDisqualified = isDisqualified,
                Message = msg
            };
        }

        private async Task FinalizeDisqualifiedTestAsync(Test test)
        {
            if (test.AssignedQuestions == null || !test.AssignedQuestions.Any())
            {
                await _context.Entry(test)
                    .Collection(t => t.AssignedQuestions)
                    .Query()
                    .Include(tq => tq.Question)
                    .LoadAsync();
            }

            var savedAnswers = new Dictionary<Guid, Guid>();
            if (!string.IsNullOrEmpty(test.CurrentAnswersJson))
            {
                try
                {
                    savedAnswers = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(test.CurrentAnswersJson) ?? new();
                }
                catch { }
            }

            int correctAnswers = 0;
            int incorrectAnswers = 0;

            foreach (var tq in test.AssignedQuestions)
            {
                if (tq.Question == null) continue;
                if (savedAnswers.TryGetValue(tq.QuestionId, out var selectedOptionId))
                {
                    if (selectedOptionId == tq.Question.CorrectAnswerId) correctAnswers++;
                    else incorrectAnswers++;
                }
            }

            decimal score = correctAnswers;
            if (test.NegativeMarkingEnabled) score -= (incorrectAnswers * 0.25m);
            if (score < 0) score = 0;

            decimal percentage = test.NumberOfQuestions > 0 ? (score / test.NumberOfQuestions) * 100m : 0m;

            test.OverallScore = score;
            test.PercentageScore = percentage;
            test.ElapsedTime = test.StartedAt.HasValue ? (DateTime.UtcNow - test.StartedAt.Value) : TimeSpan.FromMinutes(test.TimeLimitMinutes);
            test.Status = TestStatus.Completed;
            test.CompletedAt = DateTime.UtcNow;
            test.IsAutoSubmitted = true;
            test.SubmissionReason = "IntegrityViolation";

            int pointsEarned = correctAnswers * 1;
            await UpdateCandidateProfileStatsAsync(test.UserId, test.Id, pointsEarned, percentage);

            await _context.SaveChangesAsync();
        }

        private async Task<CandidateProfile?> UpdateCandidateProfileStatsAsync(
            Guid candidateUserId,
            Guid completedTestId,
            int pointsEarned,
            decimal currentTestPercentage)
        {
            var profile = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == candidateUserId);
            if (profile == null) return null;

            profile.Points += pointsEarned;
            if (profile.Points > 1000) profile.Level = CandidateLevel.Expert;
            else if (profile.Points > 300) profile.Level = CandidateLevel.Intermediate;

            var percentages = await _context.Tests
                .Where(t => t.UserId == candidateUserId &&
                            t.Id != completedTestId &&
                            (t.Status == TestStatus.Completed || t.IntegrityDisqualified || t.PercentageScore.HasValue) &&
                            t.PercentageScore.HasValue)
                .Select(t => t.PercentageScore!.Value)
                .ToListAsync();

            percentages.Add(currentTestPercentage);
            profile.Accuracy = Math.Round(percentages.Average(), 2);

            return profile;
        }
    }
}
