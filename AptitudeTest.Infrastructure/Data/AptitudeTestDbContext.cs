using AptitudeTest.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;

namespace AptitudeTest.Infrastructure.Data
{
    public class AptitudeTestDbContext : IdentityDbContext<User, IdentityRole<Guid>, Guid>
    {
        public AptitudeTestDbContext(DbContextOptions<AptitudeTestDbContext> options) : base(options)
        {
        }

        public DbSet<CandidateProfile> CandidateProfiles { get; set; }
        public DbSet<AdminProfile> AdminProfiles { get; set; }
        public DbSet<Question> Questions { get; set; }
        public DbSet<QuestionOption> QuestionOptions { get; set; }
        public DbSet<Test> Tests { get; set; }
        public DbSet<TestQuestion> TestQuestions { get; set; }
        public DbSet<QuestionStatByCategory> QuestionStatsByCategory { get; set; }
        public DbSet<AdminActivityLogEntry> AdminActivityLogs { get; set; }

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
        }
    }
}

