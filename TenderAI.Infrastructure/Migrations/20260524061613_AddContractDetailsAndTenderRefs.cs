using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContractDetailsAndTenderRefs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DetailsParsedAt",
                table: "Contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenderRegNumber",
                table: "Contracts",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_DetailsParsedAt",
                table: "Contracts",
                column: "DetailsParsedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contracts_DetailsParsedAt",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "DetailsParsedAt",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "TenderRegNumber",
                table: "Contracts");
        }
    }
}
