using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Net.Mail;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Data
{
    /// <summary>
    /// Enforces globally unique username and email across the entire platform (all organizations)
    /// while verifying a valid TenantId is assigned to every user. Uses PlatformBypass so SQL Server RLS
    /// never hides duplicate accounts belonging to other organizations.
    /// </summary>
    public class GlobalUniqueUserValidator : IUserValidator<User>
    {
        private readonly AptitudeTestDbContext _context;
        private readonly ITenantService _tenantService;

        public GlobalUniqueUserValidator(AptitudeTestDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user)
        {
            var errors = new List<IdentityError>();

            if (string.IsNullOrWhiteSpace(user.TenantId))
            {
                errors.Add(new IdentityError
                {
                    Code = "TenantRequired",
                    Description = "A valid TenantId is required for every user."
                });
                return IdentityResult.Failed(errors.ToArray());
            }

            var userName = await manager.GetUserNameAsync(user);
            if (string.IsNullOrWhiteSpace(userName))
            {
                errors.Add(new IdentityError
                {
                    Code = "InvalidUserName",
                    Description = "Username is required."
                });
            }

            var email = await manager.GetEmailAsync(user);
            if (string.IsNullOrWhiteSpace(email))
            {
                errors.Add(new IdentityError
                {
                    Code = "InvalidEmail",
                    Description = "Email address is required."
                });
            }
            else
            {
                try
                {
                    var parsed = new MailAddress(email);
                    if (!string.Equals(parsed.Address, email.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add(new IdentityError { Code = "InvalidEmail", Description = $"Email '{email}' is invalid." });
                    }
                }
                catch
                {
                    errors.Add(new IdentityError { Code = "InvalidEmail", Description = $"Email '{email}' is invalid." });
                }
            }

            if (errors.Count > 0)
            {
                return IdentityResult.Failed(errors.ToArray());
            }

            var normalizedUserName = manager.NormalizeName(userName);
            var normalizedEmail = manager.NormalizeEmail(email);

            // Bypass both EF query filters and SQL Server RLS so uniqueness is checked across all organizations
            using (_tenantService.BeginPlatformBypass())
            {
                var duplicateEmail = await _context.Users
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(u =>
                        u.Id != user.Id &&
                        u.NormalizedEmail == normalizedEmail);

                if (duplicateEmail)
                {
                    errors.Add(new IdentityError
                    {
                        Code = "DuplicateEmail",
                        Description = $"Email '{email}' is already registered."
                    });
                }

                var duplicateUserName = await _context.Users
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(u =>
                        u.Id != user.Id &&
                        u.NormalizedUserName == normalizedUserName);

                // Only surface separate username error if it differs from the duplicate email already reported
                if (duplicateUserName && !(duplicateEmail && string.Equals(normalizedUserName, normalizedEmail, StringComparison.Ordinal)))
                {
                    errors.Add(new IdentityError
                    {
                        Code = "DuplicateUserName",
                        Description = $"Username '{userName}' is already taken."
                    });
                }
            }

            return errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed(errors.ToArray());
        }
    }
}
