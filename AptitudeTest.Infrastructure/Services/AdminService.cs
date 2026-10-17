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
                Email = c.Email,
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
    }
}
