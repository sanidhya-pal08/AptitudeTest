using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Enums;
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

        public TestService(AptitudeTestDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<string> CreateAndAssignTestAsync(CreateTestRequestDto request, Guid adminUserId)
        {
            const int MIN_QUESTIONS = 10;
            const int MAX_QUESTIONS = 100;

            if (request.TotalQuestions < MIN_QUESTIONS || request.TotalQuestions > MAX_QUESTIONS)
                throw new ArgumentException("Total questions must be between " + MIN_QUESTIONS + " and " + MAX_QUESTIONS + ".");

            if (request.CandidateUserIds == null || !request.CandidateUserIds.Any())
                throw new ArgumentException("At least one candidate must be selected.");

            if (request.EasyCount + request.MediumCount + request.HardCount != request.TotalQuestions)
                throw new ArgumentException("Sum of difficulty counts must equal TotalQuestions.");

            if (request.Topics == null || !request.Topics.Any())
                throw new ArgumentException("At least one topic must be selected.");

            int timeLimit = request.TimeLimitMinutes;
            if (timeLimit < TestConfigurationConstants.MinTimeLimitMinutes || timeLimit > TestConfigurationConstants.MaxTimeLimitMinutes)
            {
                timeLimit = TestConfigurationConstants.DefaultTimeLimitMinutes;
            }

            var tenantId = _tenantService.GetTenantId();
            if (string.IsNullOrEmpty(tenantId)) throw new InvalidOperationException("TenantId cannot be null.");

            var allAvailableQuestions = await _context.Questions
                .IgnoreQueryFilters()
                .Where(q => q.Status && request.Topics.Contains(q.SubTopic))
                .ToListAsync();

            var easyAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Easy).ToList();
            var mediumAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Medium).ToList();
            var hardAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Hard).ToList();

            var actualEasyCount = Math.Min(request.EasyCount, easyAvailable.Count);
            var actualMediumCount = Math.Min(request.MediumCount, mediumAvailable.Count);
            var actualHardCount = Math.Min(request.HardCount, hardAvailable.Count);

            if (actualEasyCount == 0 && actualMediumCount == 0 && actualHardCount == 0)
                throw new InvalidOperationException("There are zero questions available in the database for the selected topics!");

            var random = new Random();

            foreach (var candidateId in request.CandidateUserIds)
            {
                var candidate = await _context.CandidateProfiles
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.UserId == candidateId);
                if (candidate == null) throw new ArgumentException("Candidate not found.");

                var seenQuestionIds = await _context.TestQuestions
                    .IgnoreQueryFilters()
                    .Where(tq => tq.Test.UserId == candidateId)
                    .Select(tq => tq.QuestionId)
                    .ToListAsync();

                var seenSet = new HashSet<Guid>(seenQuestionIds);

                List<Question> SelectQuestions(List<Question> pool, int count)
                {
                    var selected = new List<Question>();
                    var unseen = pool.Where(q => !seenSet.Contains(q.Id)).ToList();
                    var seen = pool.Where(q => seenSet.Contains(q.Id)).ToList();

                    while (selected.Count < count && unseen.Any())
                    {
                        var idx = random.Next(unseen.Count);
                        selected.Add(unseen[idx]);
                        unseen.RemoveAt(idx);
                    }

                    while (selected.Count < count && seen.Any())
                    {
                        var idx = random.Next(seen.Count);
                        selected.Add(seen[idx]);
                        seen.RemoveAt(idx);
                    }

                    return selected;
                }

                var selectedQuestions = new List<Question>();
                selectedQuestions.AddRange(SelectQuestions(easyAvailable, actualEasyCount));
                selectedQuestions.AddRange(SelectQuestions(mediumAvailable, actualMediumCount));
                selectedQuestions.AddRange(SelectQuestions(hardAvailable, actualHardCount));

                var newTest = new Test
                {
                    Id = Guid.NewGuid(),
                    TenantId = candidate.TenantId,
                    UserId = candidateId,
                    Owner = candidate,
                    CreatedByAdminUserId = adminUserId,
                    NumberOfQuestions = selectedQuestions.Count,
                    Status = TestStatus.Assigned,
                    NegativeMarkingEnabled = request.NegativeMarkingEnabled,
                    ShuffleQuestions = request.ShuffleQuestions,
                    ShuffleOptions = request.ShuffleOptions,
                    EnableIntegrityChecks = request.EnableIntegrityChecks,
                    DetectTabSwitch = request.DetectTabSwitch,
                    BlockCopyPaste = request.BlockCopyPaste,
                    RequireFullscreen = request.RequireFullscreen,
                    MaxWarnings = request.MaxWarnings < TestConfigurationConstants.MinMaxWarnings ? TestConfigurationConstants.DefaultMaxWarnings : request.MaxWarnings,
                    WarningCount = 0,
                    IntegrityDisqualified = false,
                    SubmissionReason = "Manual",
                    TimeLimitMinutes = timeLimit,
                    TopicsIncluded = JsonSerializer.Serialize(request.Topics),
                    QuestionsPerTopic = "auto",
                    DifficultyDistribution = $"E:{actualEasyCount},M:{actualMediumCount},H:{actualHardCount}"
                };

                _context.Tests.Add(newTest);

                int displayOrder = 1;
                foreach (var q in selectedQuestions)
                {
                    _context.TestQuestions.Add(new TestQuestion
                    {
                        Id = Guid.NewGuid(),
                        TenantId = candidate.TenantId,
                        TestId = newTest.Id,
                        QuestionId = q.Id,
                        DisplayOrder = displayOrder++
                    });
                }
            }

            await _context.SaveChangesAsync();
            return $"Successfully created tests for {request.CandidateUserIds.Count} candidate(s).";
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
                    ImageUrl = o.ImageUrl,
                    DisplayOrder = optDisplayOrder++
                }).ToList();

                testQuestionDtos.Add(new TestQuestionDto
                {
                    QuestionId = tq.QuestionId,
                    QuestionText = q.QuestionText,
                    ImageUrls = q.ImageUrls,
                    Difficulty = q.Difficulty.ToString(),
                    DisplayOrder = candidateDisplayOrder++,
                    Options = optDtos
                });
            }

            return new TestResponseDto
            {
                Id = test.Id,
                UserId = test.UserId,
                NumberOfQuestions = test.NumberOfQuestions,
                Status = test.Status.ToString(),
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
                .OrderByDescending(t => t.Id)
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

            return activeTests.Select(t => new TestResponseDto
            {
                Id = t.Id,
                UserId = t.UserId,
                NumberOfQuestions = t.NumberOfQuestions,
                Status = t.Status.ToString(),
                NegativeMarkingEnabled = t.NegativeMarkingEnabled,
                TimeLimitMinutes = t.TimeLimitMinutes,
                StartedAt = t.StartedAt,
                DeadlineUtc = t.DeadlineUtc,
                Topics = t.TopicsIncluded
            }).ToList();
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
                var profileExisting = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == candidateUserId);
                return new TestResultDto
                {
                    TotalQuestions = test.NumberOfQuestions,
                    CorrectAnswers = test.OverallScore ?? 0,
                    FinalScore = test.OverallScore ?? 0,
                    Percentage = test.PercentageScore ?? 0,
                    PointsEarned = (test.OverallScore ?? 0) * 1,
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

            test.OverallScore = (int)Math.Round(score);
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

            var profile = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == candidateUserId);
            int pointsEarned = correctAnswers * 1;
            if (profile != null)
            {
                profile.Points += pointsEarned;
                if (profile.Points > 1000) profile.Level = CandidateLevel.Expert;
                else if (profile.Points > 300) profile.Level = CandidateLevel.Intermediate;
            }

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

            test.OverallScore = (int)Math.Round(score);
            test.PercentageScore = percentage;
            test.ElapsedTime = TimeSpan.FromMinutes(test.TimeLimitMinutes);
            test.Status = TestStatus.Completed;
            test.CompletedAt = test.DeadlineUtc.Value;
            test.IsAutoSubmitted = true;
            test.SubmissionReason = "TimerExpiry";

            var profile = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == test.UserId);
            int pointsEarned = correctAnswers * 1;
            if (profile != null)
            {
                profile.Points += pointsEarned;
                if (profile.Points > 1000) profile.Level = CandidateLevel.Expert;
                else if (profile.Points > 300) profile.Level = CandidateLevel.Intermediate;
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<TestReviewDto> GetTestReviewAsync(Guid testId, Guid candidateUserId)
        {
            var test = await _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                        .ThenInclude(q => q.Options)
                .Include(t => t.IntegrityEvents)
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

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
                    ImageUrl = o.ImageUrl,
                    DisplayOrder = optDisplayOrder++,
                    IsCorrect = o.Id == q.CorrectAnswerId,
                    IsSelected = selectedOptId.HasValue && selectedOptId.Value == o.Id
                }).ToList();

                reviewQuestions.Add(new TestReviewQuestionDto
                {
                    QuestionId = q.Id,
                    DisplayOrder = displayIndex,
                    QuestionText = q.QuestionText,
                    ImageUrls = q.ImageUrls ?? new(),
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

            decimal calculatedScore = Math.Max(0m, correctCount - (test.NegativeMarkingEnabled ? incorrectCount * 0.25m : 0m));

            return new TestReviewDto
            {
                TestId = test.Id,
                Topics = test.TopicsIncluded,
                TotalQuestions = test.NumberOfQuestions,
                CorrectAnswers = correctCount,
                IncorrectAnswers = incorrectCount,
                UnansweredCount = unansweredCount,
                FlaggedCount = flaggedCount,
                FinalScore = calculatedScore,
                Percentage = test.NumberOfQuestions > 0 ? (calculatedScore / test.NumberOfQuestions) * 100m : 0m,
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

            test.OverallScore = (int)Math.Round(score);
            test.PercentageScore = percentage;
            test.ElapsedTime = test.StartedAt.HasValue ? (DateTime.UtcNow - test.StartedAt.Value) : TimeSpan.FromMinutes(test.TimeLimitMinutes);
            test.Status = TestStatus.Completed;
            test.CompletedAt = DateTime.UtcNow;
            test.IsAutoSubmitted = true;
            test.SubmissionReason = "IntegrityViolation";

            var profile = await _context.CandidateProfiles.FirstOrDefaultAsync(p => p.UserId == test.UserId);
            int pointsEarned = correctAnswers * 1;
            if (profile != null)
            {
                profile.Points += pointsEarned;
                if (profile.Points > 1000) profile.Level = CandidateLevel.Expert;
                else if (profile.Points > 300) profile.Level = CandidateLevel.Intermediate;
            }

            await _context.SaveChangesAsync();
        }
    }
}
