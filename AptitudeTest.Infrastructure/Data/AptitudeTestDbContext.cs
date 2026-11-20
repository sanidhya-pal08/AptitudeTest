using AptitudeTest.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;

namespace AptitudeTest.Infrastructure.Data
{
    public class AptitudeTestDbContext : IdentityDbContext<User, IdentityRole<Guid>, Guid>
    {
        private readonly AptitudeTest.Shared.Interfaces.ITenantService _tenantService;

        public AptitudeTestDbContext(DbContextOptions<AptitudeTestDbContext> options, AptitudeTest.Shared.Interfaces.ITenantService tenantService) : base(options)
        {
            _tenantService = tenantService;
        }

        public DbSet<CandidateProfile> CandidateProfiles { get; set; }
        public DbSet<AdminProfile> AdminProfiles { get; set; }
        public DbSet<Question> Questions { get; set; }
        public DbSet<QuestionOption> QuestionOptions { get; set; }
        public DbSet<Test> Tests { get; set; }
        public DbSet<TestConfiguration> TestConfigurations { get; set; }
        public DbSet<TestQuestion> TestQuestions { get; set; }
        public DbSet<QuestionStatByCategory> QuestionStatsByCategory { get; set; }
        public DbSet<AdminActivityLogEntry> AdminActivityLogs { get; set; }
        public DbSet<TestIntegrityEvent> TestIntegrityEvents { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder); // MUST call this for Identity tables!

            // User -> CandidateProfile (1-to-1)
            modelBuilder.Entity<CandidateProfile>()
                .HasKey(p => p.UserId);
            modelBuilder.Entity<CandidateProfile>()
                .HasOne(p => p.User)
                .WithOne()
                .HasForeignKey<CandidateProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // User -> AdminProfile (1-to-1)
            modelBuilder.Entity<AdminProfile>()
                .HasKey(p => p.UserId);
            modelBuilder.Entity<AdminProfile>()
                .HasOne(p => p.User)
                .WithOne()
                .HasForeignKey<AdminProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TestQuestion>()
                .HasKey(tq => new { tq.TestId, tq.QuestionId });

            modelBuilder.Entity<TestQuestion>()
                .HasOne(tq => tq.Test)
                .WithMany(t => t.AssignedQuestions)
                .HasForeignKey(tq => tq.TestId);

            modelBuilder.Entity<TestQuestion>()
                .HasOne(tq => tq.Question)
                .WithMany()
                .HasForeignKey(tq => tq.QuestionId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Test>()
                .Property(t => t.TimeLimitMinutes)
                .HasDefaultValue(45);

            modelBuilder.Entity<Test>()
                .Property(t => t.OverallScore)
                .HasColumnType("decimal(18, 2)");

            modelBuilder.Entity<Test>()
                .Property(t => t.CreatedAt)
                .HasDefaultValueSql("GETUTCDATE()");

            modelBuilder.Entity<Test>()
                .Property(t => t.ShuffleQuestions)
                .HasDefaultValue(true);

            modelBuilder.Entity<Test>()
                .Property(t => t.ShuffleOptions)
                .HasDefaultValue(true);

            modelBuilder.Entity<Test>()
                .Property(t => t.EnableIntegrityChecks)
                .HasDefaultValue(false);

            modelBuilder.Entity<Test>()
                .Property(t => t.DetectTabSwitch)
                .HasDefaultValue(true);

            modelBuilder.Entity<Test>()
                .Property(t => t.BlockCopyPaste)
                .HasDefaultValue(true);

            modelBuilder.Entity<Test>()
                .Property(t => t.RequireFullscreen)
                .HasDefaultValue(true);

            modelBuilder.Entity<Test>()
                .Property(t => t.MaxWarnings)
                .HasDefaultValue(3);

            modelBuilder.Entity<Test>()
                .Property(t => t.SubmissionReason)
                .HasDefaultValue("Manual");

            modelBuilder.Entity<TestIntegrityEvent>()
                .HasOne(e => e.Test)
                .WithMany(t => t.IntegrityEvents)
                .HasForeignKey(e => e.TestId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TestConfiguration>()
                .HasOne(tc => tc.Owner)
                .WithMany()
                .HasForeignKey(tc => tc.CandidateUserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TestConfiguration>()
                .HasOne(tc => tc.GeneratedTest)
                .WithOne()
                .HasForeignKey<TestConfiguration>(tc => tc.GeneratedTestId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.CreatedAt)
                .HasDefaultValueSql("GETUTCDATE()");

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.TimeLimitMinutes)
                .HasDefaultValue(45);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.ShuffleQuestions)
                .HasDefaultValue(true);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.ShuffleOptions)
                .HasDefaultValue(true);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.DetectTabSwitch)
                .HasDefaultValue(true);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.BlockCopyPaste)
                .HasDefaultValue(true);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.RequireFullscreen)
                .HasDefaultValue(true);

            modelBuilder.Entity<TestConfiguration>()
                .Property(tc => tc.MaxWarnings)
                .HasDefaultValue(3);

            modelBuilder.Entity<Question>()
                .Property(q => q.LockOptionOrder)
                .HasDefaultValue(false);

            // Apply Global Query Filters for Multitenancy
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (typeof(AptitudeTest.Shared.Interfaces.IMustHaveTenant).IsAssignableFrom(entityType.ClrType))
                {
                    var method = typeof(AptitudeTestDbContext).GetMethod(nameof(ApplyTenantFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    method.MakeGenericMethod(entityType.ClrType).Invoke(this, new object[] { modelBuilder });
                }
            }
        }

        private string CurrentTenantId => _tenantService.GetTenantId();

        private void ApplyTenantFilter<T>(ModelBuilder builder) where T : class, AptitudeTest.Shared.Interfaces.IMustHaveTenant
        {
            builder.Entity<T>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            foreach (var entry in ChangeTracker.Entries<AptitudeTest.Shared.Interfaces.IMustHaveTenant>().ToList())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                    case EntityState.Modified:
                        if (string.IsNullOrEmpty(entry.Entity.TenantId))
                        {
                            entry.Entity.TenantId = _tenantService.GetTenantId();
                        }
                        break;
                }
            }
            return await base.SaveChangesAsync(cancellationToken);
        }
    }
}
