using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerContractLawSyncedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "Contracts223SyncedAt",
                table: "CustomerProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Contracts44SyncedAt",
                table: "CustomerProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_Contracts223SyncedAt",
                table: "CustomerProfiles",
                column: "Contracts223SyncedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfiles_Contracts44SyncedAt",
                table: "CustomerProfiles",
                column: "Contracts44SyncedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerProfiles_Contracts223SyncedAt",
                table: "CustomerProfiles");

            migrationBuilder.DropIndex(
                name: "IX_CustomerProfiles_Contracts44SyncedAt",
                table: "CustomerProfiles");

            migrationBuilder.DropColumn(
                name: "Contracts223SyncedAt",
                table: "CustomerProfiles");

            migrationBuilder.DropColumn(
                name: "Contracts44SyncedAt",
                table: "CustomerProfiles");
        }
    }
}
