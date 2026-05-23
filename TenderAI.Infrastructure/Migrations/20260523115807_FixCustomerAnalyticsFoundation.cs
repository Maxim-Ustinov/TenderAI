using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixCustomerAnalyticsFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contracts_RegistryNumber",
                table: "Contracts");

            migrationBuilder.RenameColumn(
                name: "LastSyncedAt",
                table: "CustomerProfiles",
                newName: "ProfileSyncedAt");

            migrationBuilder.RenameIndex(
                name: "IX_CustomerProfiles_LastSyncedAt",
                table: "CustomerProfiles",
                newName: "IX_CustomerProfiles_ProfileSyncedAt");

            migrationBuilder.AddColumn<DateTime>(
                name: "ContractsSyncedAt",
                table: "CustomerProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_ContractsSyncedAt",
                table: "CustomerProfiles",
                column: "ContractsSyncedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_LawType_RegistryNumber",
                table: "Contracts",
                columns: new[] { "LawType", "RegistryNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerProfiles_ContractsSyncedAt",
                table: "CustomerProfiles");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_LawType_RegistryNumber",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ContractsSyncedAt",
                table: "CustomerProfiles");

            migrationBuilder.RenameColumn(
                name: "ProfileSyncedAt",
                table: "CustomerProfiles",
                newName: "LastSyncedAt");

            migrationBuilder.RenameIndex(
                name: "IX_CustomerProfiles_ProfileSyncedAt",
                table: "CustomerProfiles",
                newName: "IX_CustomerProfiles_LastSyncedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_RegistryNumber",
                table: "Contracts",
                column: "RegistryNumber",
                unique: true);
        }
    }
}
