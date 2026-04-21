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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.ExternalId)
               .IsUnique();

            base.OnModelCreating(modelBuilder);
        }
    }
}