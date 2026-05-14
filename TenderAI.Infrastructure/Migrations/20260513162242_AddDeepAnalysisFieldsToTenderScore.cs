using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeepAnalysisFieldsToTenderScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttachmentsFingerprint",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Confidence",
                table: "TenderScores",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeepAnalyzedAt",
                table: "TenderScores",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeepStatus",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Recommendation",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Risks",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TechnicalRequirements",
                table: "TenderScores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TokensUsed",
                table: "TenderScores",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentsFingerprint",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "DeepAnalyzedAt",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "DeepStatus",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "Recommendation",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "Risks",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "TechnicalRequirements",
                table: "TenderScores");

            migrationBuilder.DropColumn(
                name: "TokensUsed",
                table: "TenderScores");
        }
    }
}
