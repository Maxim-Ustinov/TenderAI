using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase3_RequirementsAndConditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContractConditions_DeliveryPlace",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ContractConditions_UnilateralRefusal",
                table: "Tenders",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NationalRegime",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParticipantRequirements_AdditionalInfo",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "ParticipantRequirements_Privileges",
                table: "Tenders",
                type: "text[]",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "ParticipantRequirements_Requirements",
                table: "Tenders",
                type: "text[]",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContractConditions_DeliveryPlace",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractConditions_UnilateralRefusal",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "NationalRegime",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ParticipantRequirements_AdditionalInfo",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ParticipantRequirements_Privileges",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ParticipantRequirements_Requirements",
                table: "Tenders");
        }
    }
}
