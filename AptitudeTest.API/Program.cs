using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

using AptitudeTest.Infrastructure.Data;
using AptitudeTest.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
var builder = WebApplication.CreateBuilder(args);

// Add DbContext


builder.Services.AddDbContext<AptitudeTestDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("TestConnection")));

// Add Identity
builder.Services.AddIdentity<User, IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AptitudeTestDbContext>()
    .AddDefaultTokenProviders();

// Add services to the container.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorWasm",
        builder => builder
            .SetIsOriginAllowed(_ => true) // Allows localhost dev, IIS port 80/5000/5170, and custom domains
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials());
});
builder.Services.AddAutoMapper(cfg => cfg.AddProfile<AptitudeTest.API.Controllers.MappingProfile>());
// Register Application Services
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.IAuthService, AptitudeTest.Infrastructure.Services.AuthService>();
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.IQuestionService, AptitudeTest.Infrastructure.Services.QuestionService>();
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.ITestService, AptitudeTest.Infrastructure.Services.TestService>();
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.IDashboardService, AptitudeTest.Infrastructure.Services.DashboardService>();
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.IAdminService, AptitudeTest.Infrastructure.Services.AdminService>();
builder.Services.AddSingleton<AptitudeTest.Shared.Interfaces.IFileStorageService, AptitudeTest.Infrastructure.Services.LocalFileStorageService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AptitudeTest.Shared.Interfaces.ITenantService, AptitudeTest.Infrastructure.Services.TenantService>();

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
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]))
    };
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

// Serve uploaded images from persistent folder outside publish\
var uploadRootPath = app.Configuration["Storage:UploadRootPath"]
    ?? Path.Combine(app.Environment.ContentRootPath, "Uploads");
Directory.CreateDirectory(Path.Combine(uploadRootPath, "images"));
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadRootPath),
    RequestPath = "/uploads"
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();


// Seed Data
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await AptitudeTest.Infrastructure.Data.DbInitializer.SeedRolesAndUsersAsync(services);
}
app.Run();










