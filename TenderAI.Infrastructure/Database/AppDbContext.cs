using System;
using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.Database
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Tender> Tenders { get; set; }
        public DbSet<SearchProfile> SearchProfiles { get; set; }
        public DbSet<TenderScore> TenderScores { get; set; }
        public DbSet<Alert> Alerts { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<SavedTender> SavedTenders { get; set; }
        public DbSet<PersonalTenderScore> PersonalTenderScores { get; set; }
        public DbSet<EmailVerificationCode> EmailVerificationCodes { get; set; }
        public DbSet<TenderAttachment> TenderAttachments { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.Email);
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.ExpiresAt);

            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.ExternalId)
               .IsUnique();
            modelBuilder.Entity<Alert>()
        .HasIndex(a => a.UserId);
            modelBuilder.Entity<Alert>()
                .HasIndex(a => a.TenderId);
            modelBuilder.Entity<SavedTender>()
                .HasIndex(s => s.UserId);
            modelBuilder.Entity<SavedTender>()
                .HasIndex(s => s.TenderId);
            modelBuilder.Entity<SearchProfile>()
                .HasIndex(sp => sp.UserId);
            modelBuilder.Entity<TenderScore>()
                .HasIndex(ts => ts.TenderId);

            modelBuilder.Entity<SearchProfile>()
            .HasOne(sp => sp.User)
            .WithMany(u => u.SearchProfiles)
            .HasForeignKey(sp => sp.UserId)
            .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.Customer);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.TenderProcedure);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ContractPrice);

            modelBuilder.Entity<PersonalTenderScore>()
                .HasIndex(p => new { p.ProfileId, p.TenderId })
                .IsUnique();

            modelBuilder.Entity<PersonalTenderScore>()
                .HasOne(p => p.Profile)
                .WithMany()
                .HasForeignKey(p => p.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PersonalTenderScore>()
                .HasOne(p => p.Tender)
                .WithMany()
                .HasForeignKey(p => p.TenderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TenderAttachment>()
                .HasIndex(a => new { a.TenderId, a.DeletedAt });

            modelBuilder.Entity<TenderAttachment>()
                .HasOne(a => a.Tender)
                .WithMany()
                .HasForeignKey(a => a.TenderId)
                .OnDelete(DeleteBehavior.Cascade);


            base.OnModelCreating(modelBuilder);
        }
    }
}