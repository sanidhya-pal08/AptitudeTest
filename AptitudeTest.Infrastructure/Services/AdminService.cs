using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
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

        public async Task<List<CandidateSummaryDto>> GetCandidatesAsync()
        {
            // Get users in Candidate role
            var candidates = await _userManager.GetUsersInRoleAsync("Candidate");
            var candidateIds = candidates.Select(c => c.Id).ToList();

            var profiles = await _context.CandidateProfiles
                .Where(p => candidateIds.Contains(p.UserId))
                .ToDictionaryAsync(p => p.UserId);

            return candidates.Select(c => new CandidateSummaryDto
            {
                UserId = c.Id,
                Email = c.Email,
                Level = profiles.ContainsKey(c.Id) ? profiles[c.Id].Level.ToString() : "Beginner"
            }).ToList();
        }
    }
}
