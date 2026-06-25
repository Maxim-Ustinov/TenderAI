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
        public DbSet<CustomerProfile> CustomerProfiles { get; set; }
        public DbSet<Contract> Contracts { get; set; }
        public DbSet<CustomerProfileStats> CustomerProfileStats { get; set; }
        public DbSet<ParserHealthSample> ParserHealthSamples { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.Email);
            modelBuilder.Entity<EmailVerificationCode>()
                .HasIndex(e => e.ExpiresAt);

            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.ExternalId)
               .IsUnique();
            modelBuilder.Entity<Tender>()
               .Property(t => t.SourcePlatform)
               .HasMaxLength(128)
               .HasDefaultValue("ЕИС zakupki.gov.ru");
            // LotsParseJob выбирает тендеры по условию LotsParsedAt == null.
            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.LotsParsedAt);
            // HtmlParseJob выбирает по DetailParsedAt (null/устаревшие).
            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.DetailParsedAt);
            // Ветка A: джоб участников берёт тендеры по ParticipantsParsedAt == null.
            modelBuilder.Entity<Tender>()
               .HasIndex(t => t.ParticipantsParsedAt);
            // CreatedAt — время вставки строки в нашу БД: DB-default now() на INSERT,
            // EF не трогает на UPDATE. Вторичный ключ сортировки ленты (PublishedAt
            // с ЕИС — только дата, нужен тай-брейкер «новые наверху»).
            modelBuilder.Entity<Tender>()
               .Property(t => t.CreatedAt)
               .HasDefaultValueSql("now()")
               .ValueGeneratedOnAdd();
            modelBuilder.Entity<Alert>()
        .HasIndex(a => a.UserId);
            modelBuilder.Entity<Alert>()
                .HasIndex(a => a.TenderId);
            modelBuilder.Entity<SavedTender>()
                .HasIndex(s => s.UserId);
            modelBuilder.Entity<SavedTender>()
                .HasIndex(s => s.TenderId);
            modelBuilder.Entity<Payment>()
                .HasIndex(p => p.UserId);
            modelBuilder.Entity<Payment>()
                .HasIndex(p => p.YukassaPaymentId)
                .IsUnique();
            modelBuilder.Entity<Payment>()
                .Property(p => p.Provider)
                .HasMaxLength(32)
                .HasDefaultValue("yookassa");
            modelBuilder.Entity<Payment>()
                .Property(p => p.ProductCode)
                .HasMaxLength(64)
                .HasDefaultValue("pro_month");
            modelBuilder.Entity<Payment>()
                .Property(p => p.Status)
                .HasMaxLength(64)
                .HasDefaultValue("pending");
            modelBuilder.Entity<Payment>()
                .Property(p => p.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("RUB");
            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<Payment>()
                .Property(p => p.ConfirmationUrl)
                .HasMaxLength(2048);
            modelBuilder.Entity<Payment>()
                .Property(p => p.IdempotenceKey)
                .HasMaxLength(128);
            modelBuilder.Entity<Payment>()
                .Property(p => p.YukassaPaymentId)
                .HasMaxLength(128);
            modelBuilder.Entity<Payment>()
                .Property(p => p.CreatedAt)
                .HasDefaultValueSql("now()")
                .ValueGeneratedOnAdd();
            modelBuilder.Entity<Payment>()
                .HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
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

            // ---- Customer Analytics ----------------------------------------
            // Справочник заказчиков по ИНН + лёгкие записи контрактов/договоров
            // + кеш агрегатов и AI-описание. Подробности — CLAUDE.md, пункт 8.5.

            modelBuilder.Entity<CustomerProfile>()
                .HasIndex(p => p.Inn)
                .IsUnique();
            modelBuilder.Entity<CustomerProfile>()
                .Property(p => p.Inn)
                .HasMaxLength(20);
            modelBuilder.Entity<CustomerProfile>()
                .HasIndex(p => p.ProfileSyncedAt);
            modelBuilder.Entity<CustomerProfile>()
                .HasIndex(p => p.ContractsSyncedAt);
            modelBuilder.Entity<CustomerProfile>()
                .HasIndex(p => p.Contracts44SyncedAt);
            modelBuilder.Entity<CustomerProfile>()
                .HasIndex(p => p.Contracts223SyncedAt);

            // 1:1 CustomerProfile → CustomerProfileStats (shared PK).
            modelBuilder.Entity<CustomerProfileStats>()
                .HasKey(s => s.CustomerProfileId);
            modelBuilder.Entity<CustomerProfileStats>()
                .HasOne(s => s.CustomerProfile)
                .WithOne(p => p.Stats)
                .HasForeignKey<CustomerProfileStats>(s => s.CustomerProfileId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.TotalContractsValue)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.AvgSavingsPercent)
                .HasColumnType("numeric(5,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.AvgParticipantsPerContract)
                .HasColumnType("numeric(6,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.ContractsWithoutSavingsPercent)
                .HasColumnType("numeric(5,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.SmpContractsPercent)
                .HasColumnType("numeric(5,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.TerminatedContractsPercent)
                .HasColumnType("numeric(5,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .Property(s => s.AvgContractValue)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<CustomerProfileStats>()
                .HasIndex(s => s.AdvancedAnalyticsCalculatedAt);

            // Contract — FK на CustomerProfile.Inn. Перед сохранением контрактов
            // CustomerContractsParseJob должен создать/обновить CustomerProfile.
            modelBuilder.Entity<Contract>()
                .HasIndex(c => new { c.LawType, c.RegistryNumber })
                .IsUnique();
            modelBuilder.Entity<Contract>()
                .HasIndex(c => new { c.CustomerInn, c.ConcludedAt });
            modelBuilder.Entity<Contract>()
                .HasIndex(c => c.LastSyncedAt);
            modelBuilder.Entity<Contract>()
                .HasIndex(c => c.Stage);
            // ContractDetailParseJob выбирает контракты по c.DetailsParsedAt == null.
            modelBuilder.Entity<Contract>()
                .HasIndex(c => c.DetailsParsedAt);
            // Ветка B: бэкфилл участников берёт контракты по ParticipantsParsedAt == null.
            modelBuilder.Entity<Contract>()
                .HasIndex(c => c.ParticipantsParsedAt);
            modelBuilder.Entity<Contract>()
                .Property(c => c.CustomerInn)
                .HasMaxLength(20);
            modelBuilder.Entity<Contract>()
                .Property(c => c.SupplierInn)
                .HasMaxLength(20);
            modelBuilder.Entity<Contract>()
                .Property(c => c.RegistryNumber)
                .HasMaxLength(64);
            modelBuilder.Entity<Contract>()
                .Property(c => c.SourceInternalId)
                .HasMaxLength(64);
            modelBuilder.Entity<Contract>()
                .Property(c => c.ProcurementMethod)
                .HasMaxLength(512);
            modelBuilder.Entity<Contract>()
                .Property(c => c.InitialPrice)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<Contract>()
                .Property(c => c.FinalPrice)
                .HasColumnType("numeric(20,2)");
            modelBuilder.Entity<Contract>()
                .Property(c => c.SavingsPercent)
                .HasColumnType("numeric(6,2)");
            modelBuilder.Entity<Contract>()
                .HasOne(c => c.CustomerProfile)
                .WithMany(p => p.Contracts)
                .HasForeignKey(c => c.CustomerInn)
                .HasPrincipalKey(p => p.Inn)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ParserHealthSample>()
                .HasIndex(s => new { s.ParserName, s.WindowEnd });
            modelBuilder.Entity<ParserHealthSample>()
                .HasIndex(s => s.CreatedAt);
            modelBuilder.Entity<ParserHealthSample>()
                .Property(s => s.ParserName)
                .HasMaxLength(128);
            modelBuilder.Entity<ParserHealthSample>()
                .Property(s => s.LastSnapshotPath)
                .HasMaxLength(512);

            base.OnModelCreating(modelBuilder);
        }
    }
}
