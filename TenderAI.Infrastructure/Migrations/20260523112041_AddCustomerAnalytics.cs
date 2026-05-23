using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Inn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Kpp = table.Column<string>(type: "text", nullable: true),
                    Ogrn = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(type: "text", nullable: true),
                    ShortName = table.Column<string>(type: "text", nullable: true),
                    Address = table.Column<string>(type: "text", nullable: true),
                    RegisteredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OkvedsJson = table.Column<string>(type: "text", nullable: true),
                    OkpoCode = table.Column<string>(type: "text", nullable: true),
                    OkatoCode = table.Column<string>(type: "text", nullable: true),
                    OktmoCode = table.Column<string>(type: "text", nullable: true),
                    ContactEmail = table.Column<string>(type: "text", nullable: true),
                    ContactPhone = table.Column<string>(type: "text", nullable: true),
                    IcoCodesJson = table.Column<string>(type: "text", nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SyncStatus = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerProfiles", x => x.Id);
                    table.UniqueConstraint("AK_CustomerProfiles_Inn", x => x.Inn);
                });

            migrationBuilder.CreateTable(
                name: "Contracts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RegistryNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LawType = table.Column<int>(type: "integer", nullable: false),
                    CustomerInn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SupplierInn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SupplierName = table.Column<string>(type: "text", nullable: true),
                    InitialPrice = table.Column<decimal>(type: "numeric(20,2)", nullable: true),
                    FinalPrice = table.Column<decimal>(type: "numeric(20,2)", nullable: true),
                    SavingsPercent = table.Column<decimal>(type: "numeric(6,2)", nullable: true),
                    OkpdCode = table.Column<string>(type: "text", nullable: true),
                    OkpdName = table.Column<string>(type: "text", nullable: true),
                    Stage = table.Column<string>(type: "text", nullable: true),
                    ConcludedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExecutionStartAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExecutionEndAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsTerminated = table.Column<bool>(type: "boolean", nullable: false),
                    IsSmp = table.Column<bool>(type: "boolean", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Contracts_CustomerProfiles_CustomerInn",
                        column: x => x.CustomerInn,
                        principalTable: "CustomerProfiles",
                        principalColumn: "Inn",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerProfileStats",
                columns: table => new
                {
                    CustomerProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    TotalContracts = table.Column<int>(type: "integer", nullable: false),
                    TotalContractsValue = table.Column<decimal>(type: "numeric(20,2)", nullable: false),
                    ContractsLast12Months = table.Column<int>(type: "integer", nullable: false),
                    AvgSavingsPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    AvgParticipantsPerContract = table.Column<decimal>(type: "numeric(6,2)", nullable: true),
                    UniqueSuppliersCount = table.Column<int>(type: "integer", nullable: false),
                    ContractsWithoutSavingsPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    SmpContractsCount = table.Column<int>(type: "integer", nullable: false),
                    SmpContractsPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    TerminatedContractsCount = table.Column<int>(type: "integer", nullable: false),
                    TerminatedContractsPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    AvgContractValue = table.Column<decimal>(type: "numeric(20,2)", nullable: true),
                    TopSuppliersJson = table.Column<string>(type: "text", nullable: true),
                    TopOkpdJson = table.Column<string>(type: "text", nullable: true),
                    AiSummary = table.Column<string>(type: "text", nullable: true),
                    ReliabilityScore = table.Column<int>(type: "integer", nullable: true),
                    RedFlagsJson = table.Column<string>(type: "text", nullable: true),
                    AiSummaryGeneratedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AiSummaryBasedOnContractCount = table.Column<int>(type: "integer", nullable: false),
                    AiSummaryTokensUsed = table.Column<int>(type: "integer", nullable: false),
                    CalculatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerProfileStats", x => x.CustomerProfileId);
                    table.ForeignKey(
                        name: "FK_CustomerProfileStats_CustomerProfiles_CustomerProfileId",
                        column: x => x.CustomerProfileId,
                        principalTable: "CustomerProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_CustomerInn_ConcludedAt",
                table: "Contracts",
                columns: new[] { "CustomerInn", "ConcludedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_LastSyncedAt",
                table: "Contracts",
                column: "LastSyncedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_RegistryNumber",
                table: "Contracts",
                column: "RegistryNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_Stage",
                table: "Contracts",
                column: "Stage");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_Inn",
                table: "CustomerProfiles",
                column: "Inn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_LastSyncedAt",
                table: "CustomerProfiles",
                column: "LastSyncedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Contracts");

            migrationBuilder.DropTable(
                name: "CustomerProfileStats");

            migrationBuilder.DropTable(
                name: "CustomerProfiles");
        }
    }
}
