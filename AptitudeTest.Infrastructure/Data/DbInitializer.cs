using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Data;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Data
{
    public static class DbInitializer
    {
        public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            if (EF.IsDesignTime)
                return;

            var context = serviceProvider.GetRequiredService<AptitudeTestDbContext>();
            if (!await TenantsTableExistsAsync(context))
                return;

            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<User>>();
            var tenantService = serviceProvider.GetRequiredService<ITenantService>();

            using var bypass = tenantService.BeginPlatformBypass();

            // 1. Seed Roles
            string[] roles = { AppRoles.SuperAdmin, AppRoles.TenantAdmin, AppRoles.Candidate };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                }
            }

            // 2. Ensure Default Organization exists in Master Tenants table
            var defaultTenant = await context.Tenants
                .FirstOrDefaultAsync(t => t.Slug == AppRoles.DefaultTenantSlug || t.LegacyAlias == AppRoles.LegacyDefaultTenantAlias);

            if (defaultTenant == null)
            {
                defaultTenant = new Tenant
                {
                    Id = Guid.NewGuid(),
                    Slug = AppRoles.DefaultTenantSlug,
                    LegacyAlias = AppRoles.LegacyDefaultTenantAlias,
                    Name = "Default Organization",
                    IsActive = true,
                    UseSharedQuestionBank = true,
                    StorageQuotaMb = 500,
                    CreatedAtUtc = DateTime.UtcNow
                };
                context.Tenants.Add(defaultTenant);
                await context.SaveChangesAsync();
            }

            // 3. Seed Platform SuperAdmin User (checked globally since email is unique across the app)
            var superAdminEmail = "superadmin@test.com";
            var normalizedSuperAdminEmail = userManager.NormalizeEmail(superAdminEmail);
            var existingSuperAdmin = await context.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(u => u.NormalizedEmail == normalizedSuperAdminEmail);

            if (!existingSuperAdmin)
            {
                var superAdminUser = new User
                {
                    UserName = superAdminEmail,
                    Email = superAdminEmail,
                    TenantId = AppRoles.PlatformTenantId,
                    EmailConfirmed = true
                };

                var createSuper = await userManager.CreateAsync(superAdminUser, "SuperAdmin123!");
                if (createSuper.Succeeded)
                {
                    await userManager.AddToRoleAsync(superAdminUser, AppRoles.SuperAdmin);
                    await context.SaveChangesAsync();
                }
            }

            // 4. Ensure Default Organization TenantAdmin & Candidate exist (only seed if email unused globally)
            var adminEmail = "admin@test.com";
            var normalizedAdminEmail = userManager.NormalizeEmail(adminEmail);
            bool adminExistsGlobally = await context.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(u => u.NormalizedEmail == normalizedAdminEmail);

            var candidateEmail = "user@test.com";
            var normalizedCandidateEmail = userManager.NormalizeEmail(candidateEmail);
            bool candidateExistsGlobally = await context.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(u => u.NormalizedEmail == normalizedCandidateEmail);

            using (tenantService.BeginScopedTenant(defaultTenant.Slug, defaultTenant.Name, defaultTenant.UseSharedQuestionBank))
            {
                if (!adminExistsGlobally)
                {
                    var adminUser = new User
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        TenantId = defaultTenant.Slug,
                        EmailConfirmed = true
                    };

                    var result = await userManager.CreateAsync(adminUser, "Admin123!");
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(adminUser, AppRoles.TenantAdmin);
                        context.AdminProfiles.Add(new AdminProfile
                        {
                            UserId = adminUser.Id,
                            TenantId = defaultTenant.Slug
                        });
                        await context.SaveChangesAsync();
                    }
                }

                if (!candidateExistsGlobally)
                {
                    var candidateUser = new User
                    {
                        UserName = candidateEmail,
                        Email = candidateEmail,
                        TenantId = defaultTenant.Slug,
                        EmailConfirmed = true
                    };

                    var result = await userManager.CreateAsync(candidateUser, "User123!");
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(candidateUser, AppRoles.Candidate);
                        context.CandidateProfiles.Add(new CandidateProfile
                        {
                            UserId = candidateUser.Id,
                            TenantId = defaultTenant.Slug,
                            Points = 0,
                            Accuracy = 0,
                            Level = 0
                        });
                        await context.SaveChangesAsync();
                    }
                }
            }

            // 5. Ensure platform GLOBAL starter question bank is seeded without wiping existing tenant data
            await QuestionBankSeeder.SeedRealisticQuestionsAsync(context, AppRoles.GlobalTenantId);
        }

        private static async Task<bool> TenantsTableExistsAsync(AptitudeTestDbContext context)
        {
            var conn = context.Database.GetDbConnection();
            bool shouldClose = conn.State != ConnectionState.Open;
            if (shouldClose)
            {
                await conn.OpenAsync();
            }

            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.Tenants', N'U') IS NOT NULL THEN 1 ELSE 0 END";
                var result = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(result) == 1;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (shouldClose)
                {
                    await conn.CloseAsync();
                }
            }
        }
    }
}
