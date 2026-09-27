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
        private readonly SignInManager<User> _signInManager;
        private readonly RoleManager<IdentityRole<Guid>> _roleManager;
        private readonly IConfiguration _configuration;
        private readonly IMapper _mapper;
        private readonly AptitudeTestDbContext _context;

        public AuthService(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            RoleManager<IdentityRole<Guid>> roleManager,
            IConfiguration configuration,
            IMapper mapper,
            AptitudeTestDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _configuration = configuration;
            _mapper = mapper;
            _context = context;
        }

        public async Task<string> RegisterAsync(RegisterRequestDto request)
        {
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

                return "User registered successfully as $roleName!";
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                throw new UnauthorizedAccessException("Your account is locked out due to too many failed attempts. Please try again later.");
            }

            if (!result.Succeeded)
            {
                throw new UnauthorizedAccessException("Invalid email or password.");
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Candidate";

            return new LoginResponseDto
            {
                JwtToken = GenerateJwtToken(user, role)
            };
        }

        private string GenerateJwtToken(User user, string role)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, role)
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(2),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
