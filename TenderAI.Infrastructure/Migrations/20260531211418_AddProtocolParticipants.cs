using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProtocolParticipants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AdmittedCount",
                table: "Tenders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParticipantsCount",
                table: "Tenders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ParticipantsParsedAt",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmittedCount",
                table: "Contracts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParticipantsCount",
                table: "Contracts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ParticipantsParsedAt",
                table: "Contracts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tenders_ParticipantsParsedAt",
                table: "Tenders",
                column: "ParticipantsParsedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Contracts_ParticipantsParsedAt",
                table: "Contracts",
                column: "ParticipantsParsedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tenders_ParticipantsParsedAt",
                table: "Tenders");

            migrationBuilder.DropIndex(
                name: "IX_Contracts_ParticipantsParsedAt",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "AdmittedCount",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ParticipantsCount",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ParticipantsParsedAt",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "AdmittedCount",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ParticipantsCount",
                table: "Contracts");

            migrationBuilder.DropColumn(
                name: "ParticipantsParsedAt",
                table: "Contracts");
        }
    }
}
