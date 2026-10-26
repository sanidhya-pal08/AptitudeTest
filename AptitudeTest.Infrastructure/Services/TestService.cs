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

            // On initial candidate start: snapshot start time & deadline
            if (test.Status == TestStatus.Assigned)
            {
                test.Status = TestStatus.InProgress;
                test.StartedAt = DateTime.UtcNow;
                test.DeadlineUtc = test.StartedAt.Value.AddMinutes(test.TimeLimitMinutes);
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
                SavedAnswers = savedAnswers,
                Questions = test.AssignedQuestions.OrderBy(tq => tq.DisplayOrder).Select(tq => new TestQuestionDto
                {
                    QuestionId = tq.QuestionId,
                    QuestionText = tq.Question.QuestionText,
                    ImageUrls = tq.Question.ImageUrls,
                    Difficulty = tq.Question.Difficulty.ToString(),
                    DisplayOrder = tq.DisplayOrder,
                    Options = tq.Question.Options.OrderBy(o => o.DisplayOrder).Select(o => new QuestionOptionDto
                    {
                        Id = o.Id,
                        OptionText = o.OptionText
                    }).ToList()
                }).ToList()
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
    }
}
