using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderScoreTwoStageOverallScores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerAwareOverallScore",
                table: "TenderScores",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TenderOnlyOverallScore",
                table: "TenderScores",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomerAwareOverallScore",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "TenderOnlyOverallScore",
                table: "TenderScores");
        }
    }
}
