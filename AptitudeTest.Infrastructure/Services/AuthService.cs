using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using AutoMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Services
{
    public class AuthService : IAuthService
    {
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole<Guid>> _roleManager;
        private readonly IConfiguration _configuration;
        private readonly IMapper _mapper;
        private readonly AptitudeTestDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly ITenantLookupService _tenantLookup;

        public AuthService(
            UserManager<User> userManager,
            RoleManager<IdentityRole<Guid>> roleManager,
            IConfiguration configuration,
            IMapper mapper,
            AptitudeTestDbContext context,
            ITenantService tenantService,
            ITenantLookupService tenantLookup)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
            _mapper = mapper;
            _context = context;
            _tenantService = tenantService;
            _tenantLookup = tenantLookup;
        }

        public async Task<string> RegisterAsync(RegisterRequestDto request, bool callerIsSuperAdmin, string? callerTenantId)
        {
            if (callerIsSuperAdmin)
            {
                throw new UnauthorizedAccessException(
                    "SuperAdmin cannot register users through tenant user management. Use organization onboarding or platform Tenant Admin provisioning instead.");
            }

            var requestedRole = string.IsNullOrWhiteSpace(request.Role) ? AppRoles.Candidate : request.Role.Trim();

            if (string.Equals(requestedRole, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("Only platform provisioning can create SuperAdmin accounts.");
            }

            if (!string.Equals(requestedRole, AppRoles.TenantAdmin, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requestedRole, AppRoles.Candidate, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Invalid role '{requestedRole}'. Allowed roles: '{AppRoles.TenantAdmin}' or '{AppRoles.Candidate}'.");
            }

            if (_tenantService.Mode != TenantResolutionMode.Scoped || string.IsNullOrWhiteSpace(callerTenantId))
            {
                throw new UnauthorizedAccessException("A valid tenant session is required to register users.");
            }

            var targetTenant = await _tenantLookup.ResolveTenantAsync(callerTenantId)
                ?? throw new UnauthorizedAccessException("Your organization could not be resolved.");

            // Reject spoofed cross-tenant registration attempts explicitly instead of silently falling back
            if (!string.IsNullOrWhiteSpace(request.TenantId))
            {
                var requestedSnapshot = await _tenantLookup.ResolveTenantAsync(request.TenantId);
                bool matchesCaller = requestedSnapshot != null &&
                    string.Equals(requestedSnapshot.Slug, targetTenant.Slug, StringComparison.OrdinalIgnoreCase);

                if (!matchesCaller)
                {
                    throw new UnauthorizedAccessException("Tenant Admins can only register users inside their own organization.");
                }
            }

            if (!targetTenant.IsActive)
            {
                throw new UnauthorizedAccessException($"Organization '{targetTenant.Name}' is suspended.");
            }

            string targetTenantId = targetTenant.Slug;

            using (_tenantService.BeginScopedTenant(targetTenantId, targetTenant.Name, allowGlobalQuestionBank: true))
            {
                if (targetTenant?.MaxUsers is int maxUsers && maxUsers > 0)
                {
                    int existingUserCount = await _context.Users.CountAsync();
                    if (existingUserCount >= maxUsers)
                    {
                        throw new InvalidOperationException($"Organization user quota ({maxUsers}) has been reached.");
                    }
                }

                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var user = _mapper.Map<User>(request);
                    user.Email = request.Email.Trim();
                    user.UserName = user.Email;
                    user.TenantId = targetTenantId;

                    var result = await _userManager.CreateAsync(user, request.Password);
                    if (!result.Succeeded)
                    {
                        var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Registration failed: {errors}");
                    }

                    if (!await _roleManager.RoleExistsAsync(requestedRole))
                    {
                        await _roleManager.CreateAsync(new IdentityRole<Guid>(requestedRole));
                    }

                    await _userManager.AddToRoleAsync(user, requestedRole);

                    if (string.Equals(requestedRole, AppRoles.TenantAdmin, StringComparison.OrdinalIgnoreCase))
                    {
                        _context.AdminProfiles.Add(new AdminProfile
                        {
                            UserId = user.Id,
                            TenantId = targetTenantId
                        });
                    }
                    else if (string.Equals(requestedRole, AppRoles.Candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        _context.CandidateProfiles.Add(new CandidateProfile
                        {
                            UserId = user.Id,
                            TenantId = targetTenantId,
                            Points = 0,
                            Accuracy = 0,
                            Level = 0
                        });
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return $"User registered successfully as {requestedRole} in '{targetTenant?.Name ?? "Platform"}'.";
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
        }

        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
        {
            var trimmedEmail = (request.Email ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmedEmail))
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            var normalizedEmail = _userManager.NormalizeEmail(trimmedEmail);

            // Resolve account across all organizations (email is globally unique)
            string userTenantId;
            using (_tenantService.BeginPlatformBypass())
            {
                userTenantId = await _context.Users
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(u => u.NormalizedEmail == normalizedEmail)
                    .Select(u => u.TenantId)
                    .FirstOrDefaultAsync() ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(userTenantId))
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            bool isPlatformSuperAdminLogin = string.Equals(userTenantId, AppRoles.PlatformTenantId, StringComparison.OrdinalIgnoreCase);
            string tenantDisplayName;
            bool allowGlobalBank = true;
            TenantInfoSnapshot? tenant = null;

            if (isPlatformSuperAdminLogin)
            {
                tenantDisplayName = "Platform SuperAdmin";
            }
            else
            {
                tenant = await _tenantLookup.ResolveTenantAsync(userTenantId);
                if (tenant == null)
                {
                    throw new UnauthorizedAccessException("Invalid email or password.");
                }

                tenantDisplayName = tenant.Name;
                allowGlobalBank = true;
            }

            IDisposable scope = isPlatformSuperAdminLogin
                ? _tenantService.BeginPlatformBypass()
                : _tenantService.BeginScopedTenant(tenant!.Slug, tenantDisplayName, allowGlobalBank);

            using (scope)
            {
                var user = isPlatformSuperAdminLogin
                    ? await _context.Users
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(u =>
                            u.TenantId == AppRoles.PlatformTenantId &&
                            u.NormalizedEmail == normalizedEmail)
                    : await _userManager.FindByEmailAsync(trimmedEmail);

                if (user == null)
                {
                    throw new UnauthorizedAccessException("Invalid email or password.");
                }

                if (await _userManager.IsLockedOutAsync(user))
                {
                    throw new UnauthorizedAccessException("Your account is locked out due to too many failed attempts. Please try again later.");
                }

                var passwordOk = await _userManager.CheckPasswordAsync(user, request.Password);
                if (!passwordOk)
                {
                    await _userManager.AccessFailedAsync(user);
                    throw new UnauthorizedAccessException("Invalid email or password.");
                }

                if (!isPlatformSuperAdminLogin && tenant != null && !tenant.IsActive)
                {
                    throw new UnauthorizedAccessException("This organization is currently suspended. Please contact your SuperAdmin.");
                }

                await _userManager.ResetAccessFailedCountAsync(user);

                var roles = await _userManager.GetRolesAsync(user);
                var role = roles.FirstOrDefault() ?? AppRoles.Candidate;
                if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    role = AppRoles.TenantAdmin;
                }

                return new LoginResponseDto
                {
                    JwtToken = GenerateJwtToken(user, role, tenantDisplayName),
                    TenantId = user.TenantId,
                    TenantName = tenantDisplayName,
                    Role = role
                };
            }
        }

        public async Task<bool> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                throw new ArgumentException("User account not found.");
            }

            var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException(errors);
            }

            return true;
        }

        private string GenerateJwtToken(User user, string role, string tenantName)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
                new Claim(ClaimTypes.Role, role),
                new Claim("tenant_id", user.TenantId ?? string.Empty),
                new Claim("tenant_name", tenantName ?? string.Empty)
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
