using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase4_AssuranceWarrantyBanking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BankingSupport",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Fax",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionAssurance_BankDetails",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionAssurance_Order",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExecutionAssurance_Percent",
                table: "Tenders",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExecutionAssurance_Required",
                table: "Tenders",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QualityWarranty_Period",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QualityWarranty_ProducerRequirements",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "QualityWarranty_Required",
                table: "Tenders",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QualityWarranty_ServiceInfo",
                table: "Tenders",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BankingSupport",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Fax",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ExecutionAssurance_BankDetails",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ExecutionAssurance_Order",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ExecutionAssurance_Percent",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ExecutionAssurance_Required",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "QualityWarranty_Period",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "QualityWarranty_ProducerRequirements",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "QualityWarranty_Required",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "QualityWarranty_ServiceInfo",
                table: "Tenders");
        }
    }
}
