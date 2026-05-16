using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase2_ExecutionAndFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContractExecution_Description",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ContractExecution_EndDate",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ContractExecution_IsOwnFunds",
                table: "Tenders",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ContractExecution_StartDate",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContractExecution_StartDescription",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FinancialAssuranceItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "text", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(20,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialAssuranceItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancialAssuranceItems_Tenders_TenderId",
                        column: x => x.TenderId,
                        principalTable: "Tenders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAssuranceItems_TenderId",
                table: "FinancialAssuranceItems",
                column: "TenderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinancialAssuranceItems");

            migrationBuilder.DropColumn(
                name: "ContractExecution_Description",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractExecution_EndDate",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractExecution_IsOwnFunds",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractExecution_StartDate",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractExecution_StartDescription",
                table: "Tenders");
        }
    }
}
