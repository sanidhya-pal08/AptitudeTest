using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class SuperAdminService : ISuperAdminService
    {
        private static readonly Regex SlugRegex = new("^[a-z0-9][a-z0-9_-]{1,62}$", RegexOptions.Compiled);

        private readonly AptitudeTestDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly ITenantLookupService _tenantLookup;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole<Guid>> _roleManager;

        public SuperAdminService(
            AptitudeTestDbContext context,
            ITenantService tenantService,
            ITenantLookupService tenantLookup,
            UserManager<User> userManager,
            RoleManager<IdentityRole<Guid>> roleManager)
        {
            _context = context;
            _tenantService = tenantService;
            _tenantLookup = tenantLookup;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<PlatformOverviewDto> GetPlatformOverviewAsync()
        {
            using var _ = _tenantService.BeginPlatformBypass();

            var tenants = await _context.Tenants
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .ToListAsync();

            var adminCounts = await _context.AdminProfiles
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(a => a.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, StringComparer.OrdinalIgnoreCase);

            var candidateCounts = await _context.CandidateProfiles
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(c => c.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, StringComparer.OrdinalIgnoreCase);

            var customQuestionCounts = await _context.Questions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(q => q.TenantId != AppRoles.GlobalTenantId && !q.IsDeletedOverride)
                .GroupBy(q => q.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, StringComparer.OrdinalIgnoreCase);

            var testCounts = await _context.Tests
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(t => t.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, StringComparer.OrdinalIgnoreCase);

            int globalQuestions = await _context.Questions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(q => q.TenantId == AppRoles.GlobalTenantId);

            var summaries = tenants.Select(t => new TenantSummaryDto
            {
                Id = t.Id,
                Slug = t.Slug,
                LegacyAlias = t.LegacyAlias,
                Name = t.Name,
                IsActive = t.IsActive,
                UseSharedQuestionBank = t.UseSharedQuestionBank,
                MaxUsers = t.MaxUsers,
                StorageQuotaMb = t.StorageQuotaMb,
                StorageUsedBytes = t.StorageUsedBytes,
                CreatedAtUtc = t.CreatedAtUtc,
                AdminCount = adminCounts.GetValueOrDefault(t.Slug),
                CandidateCount = candidateCounts.GetValueOrDefault(t.Slug),
                CustomQuestionCount = customQuestionCounts.GetValueOrDefault(t.Slug),
                TestCount = testCounts.GetValueOrDefault(t.Slug)
            }).ToList();

            return new PlatformOverviewDto
            {
                TotalTenants = summaries.Count,
                ActiveTenants = summaries.Count(s => s.IsActive),
                TotalAdmins = summaries.Sum(s => s.AdminCount),
                TotalCandidates = summaries.Sum(s => s.CandidateCount),
                GlobalQuestions = globalQuestions,
                CustomQuestions = summaries.Sum(s => s.CustomQuestionCount),
                TotalTests = summaries.Sum(s => s.TestCount),
                Tenants = summaries
            };
        }

        public async Task<TenantSummaryDto> CreateTenantAsync(CreateTenantRequestDto request)
        {
            var normalizedSlug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
            if (!SlugRegex.IsMatch(normalizedSlug) || AppRoles.IsReservedSlug(normalizedSlug))
            {
                throw new ArgumentException(
                    "Tenant slug must be 2-63 lowercase letters, digits, hyphens, or underscores and cannot use reserved words.");
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ArgumentException("Organization name is required.");
            }

            if (!string.IsNullOrWhiteSpace(request.InitialAdminEmail) && string.IsNullOrWhiteSpace(request.InitialAdminPassword))
            {
                throw new ArgumentException("Initial Admin password is required when Initial Admin email is supplied.");
            }

            using var bypass = _tenantService.BeginPlatformBypass();

            bool exists = await _context.Tenants
                .AsNoTracking()
                .AnyAsync(t => t.Slug == normalizedSlug || (t.LegacyAlias != null && t.LegacyAlias == normalizedSlug));

            if (exists)
            {
                throw new InvalidOperationException($"An organization with slug '{normalizedSlug}' already exists.");
            }

            if (!string.IsNullOrWhiteSpace(request.InitialAdminEmail))
            {
                await EnsureGlobalEmailAvailableAsync(request.InitialAdminEmail);
            }

            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Slug = normalizedSlug,
                Name = request.Name.Trim(),
                IsActive = true,
                UseSharedQuestionBank = true,
                MaxUsers = request.MaxUsers,
                StorageQuotaMb = request.StorageQuotaMb > 0 ? request.StorageQuotaMb : 500,
                StorageUsedBytes = 0,
                CreatedAtUtc = DateTime.UtcNow
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Tenants.Add(tenant);
                await _context.SaveChangesAsync();

                int adminCount = 0;
                if (!string.IsNullOrWhiteSpace(request.InitialAdminEmail))
                {
                    await ProvisionTenantAdminAsync(tenant, request.InitialAdminEmail, request.InitialAdminPassword!);
                    adminCount = 1;
                }

                await transaction.CommitAsync();
                _tenantLookup.InvalidateCache(tenant.Slug, tenant.LegacyAlias);

                return new TenantSummaryDto
                {
                    Id = tenant.Id,
                    Slug = tenant.Slug,
                    LegacyAlias = tenant.LegacyAlias,
                    Name = tenant.Name,
                    IsActive = tenant.IsActive,
                    UseSharedQuestionBank = tenant.UseSharedQuestionBank,
                    MaxUsers = tenant.MaxUsers,
                    StorageQuotaMb = tenant.StorageQuotaMb,
                    StorageUsedBytes = tenant.StorageUsedBytes,
                    CreatedAtUtc = tenant.CreatedAtUtc,
                    AdminCount = adminCount
                };
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<string> AddTenantAdminAsync(string slug, AddTenantAdminRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                throw new ArgumentException("Tenant Admin email and password are required.");

            var normalizedSlug = (slug ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalizedSlug) || AppRoles.IsReservedSlug(normalizedSlug))
                throw new ArgumentException($"Invalid organization '{slug}'.");

            using var bypass = _tenantService.BeginPlatformBypass();

            var tenant = await _context.Tenants
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Slug == normalizedSlug || (t.LegacyAlias != null && t.LegacyAlias == normalizedSlug));

            if (tenant == null)
                throw new KeyNotFoundException($"Organization '{slug}' was not found.");

            if (!tenant.IsActive)
                throw new InvalidOperationException($"Organization '{tenant.Name}' is suspended.");

            await EnsureGlobalEmailAvailableAsync(request.Email);

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var email = await ProvisionTenantAdminAsync(tenant, request.Email, request.Password);
                await transaction.CommitAsync();
                return email;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        private async Task EnsureGlobalEmailAvailableAsync(string rawEmail)
        {
            var trimmed = rawEmail.Trim();
            var normalizedAdminEmail = _userManager.NormalizeEmail(trimmed);
            bool emailTaken = await _context.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(u => u.NormalizedEmail == normalizedAdminEmail || u.NormalizedUserName == normalizedAdminEmail);

            if (emailTaken)
            {
                throw new InvalidOperationException($"Email '{trimmed}' is already registered.");
            }
        }

        private async Task<string> ProvisionTenantAdminAsync(Tenant tenant, string rawEmail, string password)
        {
            var email = rawEmail.Trim();
            using var scopedTenant = _tenantService.BeginScopedTenant(
                tenant.Slug,
                tenant.Name,
                tenant.UseSharedQuestionBank);

            if (tenant.MaxUsers is int maxUsers && maxUsers > 0)
            {
                int existingUserCount = await _context.Users.CountAsync();
                if (existingUserCount >= maxUsers)
                {
                    throw new InvalidOperationException($"Organization user quota ({maxUsers}) has been reached.");
                }
            }

            var adminUser = new User
            {
                Email = email,
                UserName = email,
                TenantId = tenant.Slug,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(adminUser, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create Tenant Admin: {errors}");
            }

            if (!await _roleManager.RoleExistsAsync(AppRoles.TenantAdmin))
            {
                await _roleManager.CreateAsync(new IdentityRole<Guid>(AppRoles.TenantAdmin));
            }

            await _userManager.AddToRoleAsync(adminUser, AppRoles.TenantAdmin);
            _context.AdminProfiles.Add(new AdminProfile
            {
                UserId = adminUser.Id,
                TenantId = tenant.Slug
            });
            await _context.SaveChangesAsync();
            return email;
        }
    }
}
