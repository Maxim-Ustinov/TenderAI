using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5_5_TenderPurchaseObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenderPurchaseObjects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderLotId = table.Column<Guid>(type: "uuid", nullable: false),
                    PositionNumber = table.Column<int>(type: "integer", nullable: false),
                    OkpdCode = table.Column<string>(type: "text", nullable: true),
                    OkpdDescription = table.Column<string>(type: "text", nullable: true),
                    KtruCode = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(type: "text", nullable: true),
                    Unit = table.Column<string>(type: "text", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(20,4)", nullable: true),
                    PricePerUnit = table.Column<decimal>(type: "numeric(20,2)", nullable: true),
                    Cost = table.Column<decimal>(type: "numeric(20,2)", nullable: true),
                    DetailedDescription = table.Column<string>(type: "text", nullable: true),
                    HasNationalRegime = table.Column<bool>(type: "boolean", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenderPurchaseObjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenderPurchaseObjects_TenderLots_TenderLotId",
                        column: x => x.TenderLotId,
                        principalTable: "TenderLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenderPurchaseObjects_OkpdCode",
                table: "TenderPurchaseObjects",
                column: "OkpdCode");

            migrationBuilder.CreateIndex(
                name: "IX_TenderPurchaseObjects_TenderId",
                table: "TenderPurchaseObjects",
                column: "TenderId");

            migrationBuilder.CreateIndex(
                name: "IX_TenderPurchaseObjects_TenderLotId_PositionNumber",
                table: "TenderPurchaseObjects",
                columns: new[] { "TenderLotId", "PositionNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenderPurchaseObjects");
        }
    }
}
