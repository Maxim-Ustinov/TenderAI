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
        public DbSet<DailyTokenUsage> DailyTokenUsages { get; set; }
        public DbSet<TenderLot> TenderLots { get; set; }
        public DbSet<TenderPurchaseObject> TenderPurchaseObjects { get; set; }
        public DbSet<FinancialAssuranceItem> FinancialAssuranceItems { get; set; }
        public DbSet<TenderDocument> TenderDocuments { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.Email);
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.ExpiresAt);

            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.ExternalId)
               .IsUnique();
            // LotsParseJob выбирает тендеры по условию LotsParsedAt == null.
            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.LotsParsedAt);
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
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ElectronicPlatform);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ContractExecution);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ParticipantRequirements);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ContractConditions);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.BidAssurance);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.ExecutionAssurance);
            modelBuilder.Entity<Tender>()
            .OwnsOne(t => t.QualityWarranty);

            modelBuilder.Entity<FinancialAssuranceItem>()
                .HasOne(f => f.Tender)
                .WithMany(t => t.FinancialAssurance)
                .HasForeignKey(f => f.TenderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FinancialAssuranceItem>()
                .HasIndex(f => f.TenderId);

            modelBuilder.Entity<FinancialAssuranceItem>()
                .Property(f => f.Amount)
                .HasColumnType("numeric(20,2)");

            modelBuilder.Entity<TenderDocument>()
                .HasOne(d => d.Tender)
                .WithMany(t => t.Documents)
                .HasForeignKey(d => d.TenderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TenderDocument>()
                .HasIndex(d => d.TenderId);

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

            modelBuilder.Entity<DailyTokenUsage>()
                .HasKey(d => d.Date);

            modelBuilder.Entity<TenderLot>()
                .HasIndex(l => new { l.TenderId, l.LotNumber })
                .IsUnique();
            modelBuilder.Entity<TenderLot>()
                .HasIndex(l => l.OkpdCode);
            modelBuilder.Entity<TenderLot>()
                .HasOne(l => l.Tender)
                .WithMany(t => t.Lots)
                .HasForeignKey(l => l.TenderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TenderPurchaseObject>()
                .HasOne(o => o.TenderLot)
                .WithMany(l => l.PurchaseObjects)
                .HasForeignKey(o => o.TenderLotId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TenderPurchaseObject>()
                .HasIndex(o => o.TenderId);
            modelBuilder.Entity<TenderPurchaseObject>()
                .HasIndex(o => new { o.TenderLotId, o.PositionNumber })
                .IsUnique();
            modelBuilder.Entity<TenderPurchaseObject>()
                .HasIndex(o => o.OkpdCode);

            modelBuilder.Entity<TenderPurchaseObject>()
                .Property(o => o.Quantity)
                .HasColumnType("numeric(20,4)");
            modelBuilder.Entity<TenderPurchaseObject>()
                .Property(o => o.PricePerUnit)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<TenderPurchaseObject>()
                .Property(o => o.Cost)
                .HasColumnType("numeric(20,2)");

            base.OnModelCreating(modelBuilder);
        }
    }
}
