using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace AptitudeTest.Infrastructure.Data
{
    public class AptitudeTestDbContext : IdentityDbContext<User, IdentityRole<Guid>, Guid>
    {
        private readonly ITenantService _tenantService;

        public AptitudeTestDbContext(DbContextOptions<AptitudeTestDbContext> options, ITenantService tenantService) : base(options)
        {
            _tenantService = tenantService;
        }

        public DbSet<Tenant> Tenants { get; set; }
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

        internal TenantSessionState GetCurrentSessionState()
        {
            var mode = _tenantService.Mode;
            return new TenantSessionState(
                _tenantService.TenantId,
                mode == TenantResolutionMode.PlatformBypass,
                _tenantService.AllowGlobalQuestionBank);
        }

        private int CurrentFilterMode => (int)_tenantService.Mode;
        private string CurrentTenantId => _tenantService.TenantId;
        private bool CurrentAllowGlobal => _tenantService.AllowGlobalQuestionBank;

        public IQueryable<Question> GetEffectiveQuestions()
        {
            if (_tenantService.Mode == TenantResolutionMode.PlatformBypass)
            {
                return Questions.Where(q => q.TenantId == AppRoles.GlobalTenantId && !q.IsDeletedOverride);
            }

            if (_tenantService.Mode == TenantResolutionMode.Scoped)
            {
                var tenantId = _tenantService.GetRequiredTenantId();
                var allowGlobal = _tenantService.AllowGlobalQuestionBank;

                return Questions.Where(q =>
                    (q.TenantId == tenantId && !q.IsDeletedOverride) ||
                    (allowGlobal &&
                     q.TenantId == AppRoles.GlobalTenantId &&
                     !q.IsDeletedOverride &&
                     !Questions.Any(oq =>
                         oq.TenantId == tenantId &&
                         oq.ParentGlobalQuestionId == q.Id)));
            }

            return Questions.Where(_ => false);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder); // MUST call this for Identity tables!

            // Master Tenant Catalog
            modelBuilder.Entity<Tenant>(entity =>
            {
                entity.HasKey(t => t.Id);
                entity.Property(t => t.Slug).HasMaxLength(64).IsRequired();
                entity.HasIndex(t => t.Slug).IsUnique();
                entity.Property(t => t.LegacyAlias).HasMaxLength(64);
                entity.HasIndex(t => t.LegacyAlias);
                entity.Property(t => t.Name).HasMaxLength(150).IsRequired();
                entity.Property(t => t.IsActive).HasDefaultValue(true);
                entity.Property(t => t.UseSharedQuestionBank).HasDefaultValue(true);
                entity.Property(t => t.StorageQuotaMb).HasDefaultValue(500);
                entity.Property(t => t.StorageUsedBytes).HasDefaultValue(0L);
                entity.Property(t => t.CreatedAtUtc).HasDefaultValueSql("GETUTCDATE()");
            });

            // Enforce globally unique UserName and Email across all tenants, plus TenantId index for RLS & lookups
            var userEntityMetadata = modelBuilder.Entity<User>().Metadata;
            var legacyUserNameIndex = userEntityMetadata.GetIndexes()
                .FirstOrDefault(i => string.Equals(i.GetDatabaseName(), "UserNameIndex", StringComparison.OrdinalIgnoreCase));
            if (legacyUserNameIndex != null) userEntityMetadata.RemoveIndex(legacyUserNameIndex);

            var legacyEmailIndex = userEntityMetadata.GetIndexes()
                .FirstOrDefault(i => string.Equals(i.GetDatabaseName(), "EmailIndex", StringComparison.OrdinalIgnoreCase));
            if (legacyEmailIndex != null) userEntityMetadata.RemoveIndex(legacyEmailIndex);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.NormalizedUserName)
                .IsUnique()
                .HasDatabaseName("UserNameIndex")
                .HasFilter("[NormalizedUserName] IS NOT NULL");

            modelBuilder.Entity<User>()
                .HasIndex(u => u.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("EmailIndex")
                .HasFilter("[NormalizedEmail] IS NOT NULL");

            modelBuilder.Entity<User>()
                .HasIndex(u => u.TenantId)
                .HasDatabaseName("IX_AspNetUsers_TenantId");

            // User -> CandidateProfile (1-to-1)
            modelBuilder.Entity<CandidateProfile>()
                .HasKey(p => p.UserId);
            modelBuilder.Entity<CandidateProfile>()
                .HasOne(p => p.User)
                .WithOne()
                .HasForeignKey<CandidateProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<CandidateProfile>()
                .HasIndex(p => new { p.TenantId, p.Points, p.Accuracy });
            modelBuilder.Entity<CandidateProfile>()
                .HasIndex(p => new { p.TenantId, p.UserId })
                .IsUnique();

            // User -> AdminProfile (1-to-1)
            modelBuilder.Entity<AdminProfile>()
                .HasKey(p => p.UserId);
            modelBuilder.Entity<AdminProfile>()
                .HasOne(p => p.User)
                .WithOne()
                .HasForeignKey<AdminProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<AdminProfile>()
                .HasIndex(p => new { p.TenantId, p.UserId })
                .IsUnique();

            modelBuilder.Entity<AdminActivityLogEntry>()
                .HasIndex(a => new { a.TenantId, a.Timestamp });

            modelBuilder.Entity<TestQuestion>()
                .HasKey(tq => new { tq.TestId, tq.QuestionId });
            modelBuilder.Entity<TestQuestion>()
                .HasIndex(tq => new { tq.TenantId, tq.TestId, tq.QuestionId });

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

            modelBuilder.Entity<Test>()
                .HasIndex(t => new { t.TenantId, t.UserId, t.Status, t.CompletedAt });

            modelBuilder.Entity<TestIntegrityEvent>()
                .HasOne(e => e.Test)
                .WithMany(t => t.IntegrityEvents)
                .HasForeignKey(e => e.TestId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<TestIntegrityEvent>()
                .HasIndex(e => new { e.TenantId, e.TestId, e.TimestampUtc });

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

            modelBuilder.Entity<TestConfiguration>()
                .HasIndex(tc => new { tc.TenantId, tc.CandidateUserId, tc.GeneratedTestId });

            modelBuilder.Entity<Question>()
                .Property(q => q.LockOptionOrder)
                .HasDefaultValue(false);
            modelBuilder.Entity<Question>()
                .Property(q => q.IsDeletedOverride)
                .HasDefaultValue(false);
            modelBuilder.Entity<Question>()
                .Property(q => q.Category)
                .HasMaxLength(150);
            modelBuilder.Entity<Question>()
                .Property(q => q.SubTopic)
                .HasMaxLength(200);
            modelBuilder.Entity<Question>()
                .HasIndex(q => new { q.TenantId, q.Status, q.Difficulty, q.Category, q.SubTopic });
            modelBuilder.Entity<Question>()
                .HasIndex(q => new { q.TenantId, q.ParentGlobalQuestionId })
                .IsUnique()
                .HasFilter("[ParentGlobalQuestionId] IS NOT NULL");

            modelBuilder.Entity<QuestionOption>()
                .HasIndex(o => new { o.TenantId, o.QuestionId, o.DisplayOrder });

            modelBuilder.Entity<QuestionStatByCategory>()
                .Property(s => s.Category)
                .HasMaxLength(150);
            modelBuilder.Entity<QuestionStatByCategory>()
                .HasIndex(s => new { s.TenantId, s.CandidateProfileUserId, s.Category });

            // Enforce nvarchar(64) and Fail-Closed Global Query Filters across all IMustHaveTenant entities
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (typeof(IMustHaveTenant).IsAssignableFrom(entityType.ClrType))
                {
                    modelBuilder.Entity(entityType.ClrType)
                        .Property(nameof(IMustHaveTenant.TenantId))
                        .HasMaxLength(64)
                        .IsRequired();

                    if (entityType.ClrType == typeof(Question) || entityType.ClrType == typeof(QuestionOption))
                    {
                        var method = typeof(AptitudeTestDbContext).GetMethod(
                            nameof(ApplySharedBankTenantFilter),
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        method!.MakeGenericMethod(entityType.ClrType).Invoke(this, new object[] { modelBuilder });
                    }
                    else
                    {
                        var method = typeof(AptitudeTestDbContext).GetMethod(
                            nameof(ApplyStrictTenantFilter),
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        method!.MakeGenericMethod(entityType.ClrType).Invoke(this, new object[] { modelBuilder });
                    }
                }
            }
        }

        private void ApplyStrictTenantFilter<T>(ModelBuilder builder) where T : class, IMustHaveTenant
        {
            builder.Entity<T>().HasQueryFilter(e =>
                CurrentFilterMode == (int)TenantResolutionMode.PlatformBypass ||
                (CurrentFilterMode == (int)TenantResolutionMode.Scoped && e.TenantId == CurrentTenantId));
        }

        private void ApplySharedBankTenantFilter<T>(ModelBuilder builder) where T : class, IMustHaveTenant
        {
            builder.Entity<T>().HasQueryFilter(e =>
                CurrentFilterMode == (int)TenantResolutionMode.PlatformBypass ||
                (CurrentFilterMode == (int)TenantResolutionMode.Scoped &&
                 (e.TenantId == CurrentTenantId || (CurrentAllowGlobal && e.TenantId == AppRoles.GlobalTenantId))));
        }

        public override int SaveChanges()
        {
            EnforceTenantOwnershipOnSave();
            return base.SaveChanges();
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            EnforceTenantOwnershipOnSave();
            return await base.SaveChangesAsync(cancellationToken);
        }

        private void EnforceTenantOwnershipOnSave()
        {
            var tenantEntries = ChangeTracker.Entries<IMustHaveTenant>()
                .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified || e.State == EntityState.Deleted)
                .ToList();

            if (tenantEntries.Count == 0)
            {
                return;
            }

            var mode = _tenantService.Mode;
            if (mode == TenantResolutionMode.Unresolved)
            {
                throw new UnauthorizedAccessException("Cannot persist tenant-owned entities without a resolved tenant context.");
            }

            if (mode == TenantResolutionMode.Scoped)
            {
                var currentTenantId = _tenantService.GetRequiredTenantId();

                foreach (var entry in tenantEntries)
                {
                    if (entry.State == EntityState.Added)
                    {
                        // Never allow caller payloads to spoof a different TenantId inside Scoped mode
                        entry.Entity.TenantId = currentTenantId;
                    }
                    else
                    {
                        var originalTenantId = entry.OriginalValues.GetValue<string>(nameof(IMustHaveTenant.TenantId));
                        if (!string.Equals(originalTenantId, currentTenantId, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new UnauthorizedAccessException(
                                $"Cross-tenant or read-only global modification denied for {entry.Metadata.ClrType.Name}.");
                        }

                        if (entry.State == EntityState.Modified)
                        {
                            // Make TenantId immutable after creation in Scoped mode
                            entry.Entity.TenantId = originalTenantId;
                            entry.Property(nameof(IMustHaveTenant.TenantId)).IsModified = false;
                        }
                    }
                }
            }
            else if (mode == TenantResolutionMode.PlatformBypass)
            {
                foreach (var entry in tenantEntries)
                {
                    if (entry.State == EntityState.Added && string.IsNullOrWhiteSpace(entry.Entity.TenantId))
                    {
                        throw new InvalidOperationException(
                            $"Entity {entry.Metadata.ClrType.Name} requires an explicit TenantId in PlatformBypass mode.");
                    }
                }
            }
        }
    }
}
