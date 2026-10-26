using AutoMapper;
using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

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

        public AuthService(
            UserManager<User> userManager,
            RoleManager<IdentityRole<Guid>> roleManager,
            IConfiguration configuration,
            IMapper mapper,
            AptitudeTestDbContext context,
            ITenantService tenantService)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
            _mapper = mapper;
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<string> RegisterAsync(RegisterRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.TenantId))
                throw new ArgumentException("TenantId is required to register.");
                
            _tenantService.SetTenantId(request.TenantId);

            var roleName = string.IsNullOrWhiteSpace(request.Role) ? "Candidate" : request.Role;
            
            // Security constraint: We only allow these two core profiles currently.
            if (roleName != "Admin" && roleName != "Candidate")
            {
                throw new Exception($"Invalid role: {roleName}. Must be 'Admin' or 'Candidate'.");
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var user = _mapper.Map<User>(request);

                var result = await _userManager.CreateAsync(user, request.Password);
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new Exception($"Registration failed: {errors}");
                }

                if (!await _roleManager.RoleExistsAsync(roleName))
                {
                    await _roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
                }

                await _userManager.AddToRoleAsync(user, roleName);

                // Profile Branching Logic
                if (roleName == "Admin")
                {
                    var adminProfile = new AdminProfile { UserId = user.Id };
                    _context.AdminProfiles.Add(adminProfile);
                }
                else if (roleName == "Candidate")
                {
                    var candidateProfile = new CandidateProfile 
                    { 
                        UserId = user.Id,
                        Points = 0,
                        Accuracy = 0,
                        Level = 0 // Equivalent to Beginner enum value
                    };
                    _context.CandidateProfiles.Add(candidateProfile);
                }

                // Save profile insertions
                await _context.SaveChangesAsync();
                
                // Commit everything (User, Role Assignment, Profile) atomically
                await transaction.CommitAsync();

                return $"User registered successfully as {roleName}!";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.TenantId))
                throw new ArgumentException("TenantId is required to login.");
                
            _tenantService.SetTenantId(request.TenantId);

            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                throw new UnauthorizedAccessException("Your account is locked out due to too many failed attempts. Please try again later.");
            }

            var result = await _userManager.CheckPasswordAsync(user, request.Password);

            if (!result)
            {
                await _userManager.AccessFailedAsync(user);
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            await _userManager.ResetAccessFailedCountAsync(user);

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Candidate";

            return new LoginResponseDto
            {
                JwtToken = GenerateJwtToken(user, role)
            };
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

        private string GenerateJwtToken(User user, string role)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, role),
                new Claim("tenant_id", user.TenantId ?? string.Empty)
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]));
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
