using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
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

            var tenantId = _tenantService.GetTenantId();
            if (string.IsNullOrEmpty(tenantId)) throw new InvalidOperationException("TenantId cannot be null.");

            var allAvailableQuestions = await _context.Questions
                .IgnoreQueryFilters()
                .Where(q => q.Status && request.Topics.Contains(q.SubTopic))
                .ToListAsync();

            var easyAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Easy).ToList();
            var mediumAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Medium).ToList();
            var hardAvailable = allAvailableQuestions.Where(q => q.Difficulty == Difficulty.Hard).ToList();

            // Gracefully handle shortages by capping the requested count to what's actually available in the DB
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
            
            if (test.Status == TestStatus.Assigned)
            {
                test.Status = TestStatus.InProgress;
                await _context.SaveChangesAsync();
            }

            return new TestResponseDto
            {
                Id = test.Id,
                UserId = test.UserId,
                NumberOfQuestions = test.NumberOfQuestions,
                Status = test.Status.ToString(),
                NegativeMarkingEnabled = test.NegativeMarkingEnabled,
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
                .Where(t => t.UserId == candidateUserId && t.Status != TestStatus.Completed)
                .OrderByDescending(t => t.Id)
                .ToListAsync();

            return tests.Select(t => new TestResponseDto
            {
                Id = t.Id,
                UserId = t.UserId,
                NumberOfQuestions = t.NumberOfQuestions,
                Status = t.Status.ToString(),
                NegativeMarkingEnabled = t.NegativeMarkingEnabled, Topics = t.TopicsIncluded,
                // We don't need questions for the summary list
            }).ToList();
        }

        public async Task<TestResultDto> SubmitTestAsync(Guid testId, Guid candidateUserId, SubmitTestRequestDto request)
        {
            var test = await _context.Tests
                .Include(t => t.AssignedQuestions)
                    .ThenInclude(tq => tq.Question)
                .FirstOrDefaultAsync(t => t.Id == testId && t.UserId == candidateUserId);

            if (test == null) throw new ArgumentException("Test not found.");
            if (test.Status == TestStatus.Completed) throw new InvalidOperationException("Test already completed.");

            int correctAnswers = 0;
            int incorrectAnswers = 0;

            foreach (var tq in test.AssignedQuestions)
            {
                if (request.Answers.TryGetValue(tq.QuestionId, out var selectedOptionId))
                {
                    if (selectedOptionId == tq.Question.CorrectAnswerId) correctAnswers++;
                    else incorrectAnswers++;
                }
            }

            decimal score = correctAnswers;
            if (test.NegativeMarkingEnabled) score -= (incorrectAnswers * 0.25m);
            if (score < 0) score = 0;

            decimal percentage = (score / test.NumberOfQuestions) * 100m;

            test.OverallScore = (int)Math.Round(score);
            test.PercentageScore = percentage;
            test.ElapsedTime = request.TimeTaken;
            test.Status = TestStatus.Completed;
            test.CompletedAt = DateTime.UtcNow;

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
                NewLevel = profile?.Level.ToString() ?? "Beginner"
            };
        }
    }
}





