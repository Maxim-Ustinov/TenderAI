using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchProfileName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenderScores_TenderId",
                table: "TenderScores");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "SearchProfiles",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenderScores_TenderId",
                table: "TenderScores",
                column: "TenderId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenderScores_TenderId",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "SearchProfiles");

            migrationBuilder.CreateIndex(
                name: "IX_TenderScores_TenderId",
                table: "TenderScores",
                column: "TenderId");
        }
    }
}
