using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalScoreAndProfitabilityToInt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM ""TenderScores"";");

            migrationBuilder.DropColumn(
                name: "WinChance",
                table: "TenderScores");

            migrationBuilder.RenameColumn(
                name: "Reasoning",
                table: "TenderScores",
                newName: "Description");

            migrationBuilder.Sql(@"
    ALTER TABLE ""TenderScores""
    ALTER COLUMN ""Profitability"" TYPE integer USING 0,
    ALTER COLUMN ""Profitability"" SET NOT NULL,
    ALTER COLUMN ""Profitability"" SET DEFAULT 0;
");

            migrationBuilder.Sql(@"
    ALTER TABLE ""TenderScores""
    ALTER COLUMN ""Competition"" TYPE integer USING 0,
    ALTER COLUMN ""Competition"" SET NOT NULL,
    ALTER COLUMN ""Competition"" SET DEFAULT 0;
");



            migrationBuilder.AddColumn<int>(
                name: "MinProfitability",
                table: "SearchProfiles",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PersonalTenderScores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    WinChance = table.Column<int>(type: "integer", nullable: false),
                    Reasoning = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalTenderScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PersonalTenderScores_SearchProfiles_ProfileId",
                        column: x => x.ProfileId,
                        principalTable: "SearchProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PersonalTenderScores_Tenders_TenderId",
                        column: x => x.TenderId,
                        principalTable: "Tenders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalTenderScores_ProfileId_TenderId",
                table: "PersonalTenderScores",
                columns: new[] { "ProfileId", "TenderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalTenderScores_TenderId",
                table: "PersonalTenderScores",
                column: "TenderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PersonalTenderScores");

            migrationBuilder.DropColumn(
                name: "MinProfitability",
                table: "SearchProfiles");

            migrationBuilder.AlterColumn<string>(
                name: "Profitability",
                table: "TenderScores",
                type: "text",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "Competition",
                table: "TenderScores",
                type: "text",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "TenderScores",
                newName: "Reasoning");

            migrationBuilder.AddColumn<int>(
                name: "WinChance",
                table: "TenderScores",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

    }
}
