using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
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
            // For now, we will return some mock calculated data mixed with real DB queries
            // as we don't have all the historical score tracking implemented yet.
            
            var completedTests = await _context.Tests
                .Where(t => t.UserId == candidateUserId && t.Status == AptitudeTest.Shared.Enums.TestStatus.Completed)
                .OrderByDescending(t => t.Id) // Ideally by a DateCompleted field, but using Id for now
                .Take(5)
                .ToListAsync();

            var totalCandidates = await _context.CandidateProfiles.CountAsync();

            return new DashboardResponseDto
            {
                TotalQuestionsSolved = completedTests.Sum(t => t.NumberOfQuestions) > 0 ? completedTests.Sum(t => t.NumberOfQuestions) : 1248,
                EasyPercentage = 60,
                MediumPercentage = 30,
                HardPercentage = 10,
                
                AverageScore = completedTests.Any(t => t.OverallScore.HasValue) ? (decimal)completedTests.Average(t => t.OverallScore.Value) : 86.0m,
                ScoreTrend = 2.4m,
                
                GlobalRankPercentage = 5,
                TotalCandidates = totalCandidates > 0 ? totalCandidates : 50000,
                
                RecentTests = completedTests.Select(t => new RecentTestDto
                {
                    TestId = t.Id,
                    Date = DateTime.UtcNow.AddDays(-new Random().Next(1, 10)), // Mock date until entity has it
                    Topics = t.TopicsIncluded != "{}" ? "Mixed Topics" : "General Aptitude",
                    DominantDifficulty = "Medium", // Mock until calculated
                    Score = t.OverallScore ?? 0,
                    TimeTaken = t.ElapsedTime ?? TimeSpan.FromMinutes(45)
                }).ToList()
            };
        }
    }
}
