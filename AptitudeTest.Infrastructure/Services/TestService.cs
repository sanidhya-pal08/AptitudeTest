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
            // 1. Validation
            // We use constants for limits, which can be extracted to configuration later
            const int MIN_QUESTIONS = 10;
            const int MAX_QUESTIONS = 100;

            if (request.TotalQuestions < MIN_QUESTIONS || request.TotalQuestions > MAX_QUESTIONS)
            {
                throw new ArgumentException($"Total questions must be between {MIN_QUESTIONS} and {MAX_QUESTIONS}.");
            }

            if (request.EasyCount + request.MediumCount + request.HardCount != request.TotalQuestions)
            {
                throw new ArgumentException("The sum of Easy, Medium, and Hard questions must equal the total number of questions.");
            }

            if (!request.CandidateUserIds.Any())
            {
                throw new ArgumentException("At least one candidate must be selected.");
            }

            if (!request.Topics.Any())
            {
                throw new ArgumentException("At least one topic must be selected.");
            }

            // 2. Query Available Questions matching the criteria (Active + Approved conceptually, but we only have Status for now)
            var availableQuestions = await _context.Questions
                .Where(q => request.Topics.Contains(q.SubTopic) && q.Status == QuestionStatus.Active)
                .ToListAsync();

            var easyAvailable = availableQuestions.Where(q => q.Difficulty == Difficulty.Easy).ToList();
            var mediumAvailable = availableQuestions.Where(q => q.Difficulty == Difficulty.Medium).ToList();
            var hardAvailable = availableQuestions.Where(q => q.Difficulty == Difficulty.Hard).ToList();

            if (easyAvailable.Count < request.EasyCount)
                throw new InvalidOperationException($"Not enough Easy questions available. Requested {request.EasyCount}, found {easyAvailable.Count}.");
            if (mediumAvailable.Count < request.MediumCount)
                throw new InvalidOperationException($"Not enough Medium questions available. Requested {request.MediumCount}, found {mediumAvailable.Count}.");
            if (hardAvailable.Count < request.HardCount)
                throw new InvalidOperationException($"Not enough Hard questions available. Requested {request.HardCount}, found {hardAvailable.Count}.");

            var random = new Random();

            // 3. Process each candidate
            foreach (var candidateId in request.CandidateUserIds)
            {
                // Verify candidate exists in this tenant
                var candidate = await _context.CandidateProfiles.FirstOrDefaultAsync(c => c.UserId == candidateId);
                if (candidate == null)
                {
                    throw new ArgumentException($"Candidate with ID {candidateId} not found.");
                }

                // Get previously seen questions for this candidate
                var seenQuestionIds = await _context.TestQuestions
                    .Include(tq => tq.Test)
                    .Where(tq => tq.Test.UserId == candidateId)
                    .Select(tq => tq.QuestionId)
                    .ToListAsync();

                var seenSet = new HashSet<Guid>(seenQuestionIds);

                // Helper to select questions prioritizing unseen ones
                List<Question> SelectQuestions(List<Question> pool, int count)
                {
                    var unseen = pool.Where(q => !seenSet.Contains(q.Id)).OrderBy(x => random.Next()).ToList();
                    var seen = pool.Where(q => seenSet.Contains(q.Id)).OrderBy(x => random.Next()).ToList();

                    var selected = new List<Question>();
                    selected.AddRange(unseen.Take(count));

                    if (selected.Count < count)
                    {
                        var remainingNeeded = count - selected.Count;
                        selected.AddRange(seen.Take(remainingNeeded));
                    }

                    return selected;
                }

                var selectedQuestions = new List<Question>();
                selectedQuestions.AddRange(SelectQuestions(easyAvailable, request.EasyCount));
                selectedQuestions.AddRange(SelectQuestions(mediumAvailable, request.MediumCount));
                selectedQuestions.AddRange(SelectQuestions(hardAvailable, request.HardCount));

                // Shuffle the final list for display order
                selectedQuestions = selectedQuestions.OrderBy(x => random.Next()).ToList();

                var newTest = new Test
                {
                    Id = Guid.NewGuid(),
                    UserId = candidateId,
                    CreatedByAdminUserId = adminUserId,
                    NumberOfQuestions = request.TotalQuestions,
                    NegativeMarkingEnabled = request.NegativeMarkingEnabled,
                    Status = TestStatus.Incomplete,
                    TopicsIncluded = JsonSerializer.Serialize(request.Topics),
                    QuestionsPerTopic = "{}", // We can leave this empty or compute it
                    DifficultyDistribution = JsonSerializer.Serialize(new { Easy = request.EasyCount, Medium = request.MediumCount, Hard = request.HardCount })
                };

                _context.Tests.Add(newTest);

                int displayOrder = 1;
                foreach (var q in selectedQuestions)
                {
                    _context.TestQuestions.Add(new TestQuestion
                    {
                        Id = Guid.NewGuid(),
                        TestId = newTest.Id,
                        QuestionId = q.Id,
                        DisplayOrder = displayOrder++
                    });
                }
            }

            await _context.SaveChangesAsync();
            return $"Successfully created tests for {request.CandidateUserIds.Count} candidate(s).";
        }
    }
}
