using AptitudeTest.API.Middleware;
using AptitudeTest.Domain.Entities;
using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Infrastructure.Services;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<TenantCommandInterceptor>();

// Add DbContext with SQL Server RLS Session Context Interceptor
builder.Services.AddDbContext<AptitudeTestDbContext>((sp, options) =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("TestConnection"))
           .AddInterceptors(sp.GetRequiredService<TenantCommandInterceptor>()));

// Add Identity and enforce globally unique email/username across all organizations (bypassing RLS during check)
builder.Services.AddIdentity<User, IdentityRole<Guid>>(options =>
    {
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<AptitudeTestDbContext>()
    .AddDefaultTokenProviders();

builder.Services.RemoveAll<IUserValidator<User>>();
builder.Services.AddScoped<IUserValidator<User>, GlobalUniqueUserValidator>();

// Add services to the container.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorWasm",
        policy => policy
            .SetIsOriginAllowed(_ => true) // Allows localhost dev, IIS port 80/5000/5170, and custom domains
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
});
builder.Services.AddAutoMapper(cfg => cfg.AddProfile<AptitudeTest.API.Controllers.MappingProfile>());

// Register Application Services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<ITestService, TestService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<ISuperAdminService, SuperAdminService>();
builder.Services.AddScoped<ITenantLookupService, TenantLookupService>();
builder.Services.AddSingleton<IMediaUrlService, MediaUrlService>();
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantService, TenantService>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AppPolicies.RequireSuperAdmin, policy =>
        policy.RequireRole(AppRoles.SuperAdmin));

    options.AddPolicy(AppPolicies.RequireTenantAdmin, policy =>
        policy.RequireRole(AppRoles.TenantAdmin));

    options.AddPolicy(AppPolicies.RequireTenantAdminOrAbove, policy =>
        policy.RequireRole(AppRoles.TenantAdmin, AppRoles.SuperAdmin));
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Only redirect to HTTPS if explicitly configured in appsettings
if (app.Configuration.GetValue<bool>("EnableHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowBlazorWasm");

// Ensure persistent tenant-isolated upload directory exists (served ONLY via HMAC-signed /api/uploads/file)
var uploadRootPath = app.Configuration["Storage:UploadRootPath"]
    ?? Path.Combine(app.Environment.ContentRootPath, "Uploads");
Directory.CreateDirectory(Path.Combine(uploadRootPath, "tenants", "global", "images"));

app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

app.MapControllers();

// Seed Data (skips gracefully during EF design-time before new tables exist)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbInitializer.SeedRolesAndUsersAsync(services);
}
app.Run();
