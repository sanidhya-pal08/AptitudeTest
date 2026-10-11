using AptitudeTest.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AptitudeTest.Infrastructure.Data
{
    public static class DbInitializer
    {
        public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<User>>();
            var context = serviceProvider.GetRequiredService<AptitudeTestDbContext>();
            var tenantService = serviceProvider.GetRequiredService<AptitudeTest.Shared.Interfaces.ITenantService>();

            tenantService.SetTenantId("DefaultTenant");

            // 1. Seed Roles
            string[] roles = { "Admin", "Candidate" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                }
            }

            // 2. Seed Admin User
            var adminEmail = "admin@test.com";
            if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                var adminUser = new User
                {
                    UserName = adminEmail,
                    Email = adminEmail
                };
                
                var result = await userManager.CreateAsync(adminUser, "Admin123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                    context.AdminProfiles.Add(new AdminProfile { UserId = adminUser.Id });
                    await context.SaveChangesAsync();
                }
            }

            // 3. Seed Normal Candidate User
            var candidateEmail = "user@test.com";
            if (await userManager.FindByEmailAsync(candidateEmail) == null)
            {
                var candidateUser = new User
                {
                    UserName = candidateEmail,
                    Email = candidateEmail
                };
                
                var result = await userManager.CreateAsync(candidateUser, "User123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(candidateUser, "Candidate");
                    context.CandidateProfiles.Add(new CandidateProfile 
                    { 
                        UserId = candidateUser.Id,
                        Points = 0,
                        Accuracy = 0,
                        Level = 0 
                    });
                    await context.SaveChangesAsync();
                }
            }

            // 4. Seed Questions
            await QuestionBankSeeder.SeedRealisticQuestionsAsync(context);
        }
    }
}
