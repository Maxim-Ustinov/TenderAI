using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5_1_BidAssurance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BidAssurance_Amount",
                table: "Tenders",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BidAssurance_BankDetails",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BidAssurance_Order",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BidAssurance_Percent",
                table: "Tenders",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "BidAssurance_Required",
                table: "Tenders",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BidAssurance_Amount",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "BidAssurance_BankDetails",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "BidAssurance_Order",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "BidAssurance_Percent",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "BidAssurance_Required",
                table: "Tenders");
        }
    }
}
