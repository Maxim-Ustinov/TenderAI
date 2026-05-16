using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase1_ExtendLotsAndPlatform : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ElectronicPlatform_Name",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ElectronicPlatform_Url",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlanGraphPosition",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DetailedDescription",
                table: "TenderLots",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PricePerUnit",
                table: "TenderLots",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Quantity",
                table: "TenderLots",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                table: "TenderLots",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ElectronicPlatform_Name",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ElectronicPlatform_Url",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "PlanGraphPosition",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "DetailedDescription",
                table: "TenderLots");

            migrationBuilder.DropColumn(
                name: "PricePerUnit",
                table: "TenderLots");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "TenderLots");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "TenderLots");
        }
    }
}
