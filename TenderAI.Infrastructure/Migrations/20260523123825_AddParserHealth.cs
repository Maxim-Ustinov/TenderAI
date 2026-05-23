using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddParserHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ParserHealthSamples",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParserName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    WindowStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WindowEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AttemptsTotal = table.Column<int>(type: "integer", nullable: false),
                    SuccessTotal = table.Column<int>(type: "integer", nullable: false),
                    FailedTransport = table.Column<int>(type: "integer", nullable: false),
                    FailedStructural = table.Column<int>(type: "integer", nullable: false),
                    FailedSemantic = table.Column<int>(type: "integer", nullable: false),
                    FieldsExtractionStatsJson = table.Column<string>(type: "text", nullable: true),
                    IssuesJson = table.Column<string>(type: "text", nullable: true),
                    LastSnapshotPath = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParserHealthSamples", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParserHealthSamples_CreatedAt",
                table: "ParserHealthSamples",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ParserHealthSamples_ParserName_WindowEnd",
                table: "ParserHealthSamples",
                columns: new[] { "ParserName", "WindowEnd" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParserHealthSamples");
        }
    }
}
