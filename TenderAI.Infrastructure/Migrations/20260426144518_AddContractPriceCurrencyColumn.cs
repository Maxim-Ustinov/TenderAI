using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContractPriceCurrencyColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Deadline",
                table: "Tenders",
                newName: "TenderProcedure_ProposalDate");

            migrationBuilder.RenameColumn(
                name: "CustomerName",
                table: "Tenders",
                newName: "Customer_ResponsiblePerson");

            migrationBuilder.RenameColumn(
                name: "Budget",
                table: "Tenders",
                newName: "ContractPrice_StartPrice");

            migrationBuilder.AddColumn<string>(
                name: "ContractPrice_Currency",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContractPrice_IKZ",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_AdditionalInformation",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Email",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Inn",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Kpp",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Location",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Ogrn",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Organization",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_PhoneNumber",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_PostalAddress",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Customer_Region",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TenderProcedure_ApplicationDeadline",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TenderProcedure_ApplicationStartAt",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TenderProcedure_DeterminingSupplierTime",
                table: "Tenders",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContractPrice_Currency",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "ContractPrice_IKZ",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_AdditionalInformation",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Email",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Inn",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Kpp",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Location",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Ogrn",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Organization",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_PhoneNumber",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_PostalAddress",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "Customer_Region",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "TenderProcedure_ApplicationDeadline",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "TenderProcedure_ApplicationStartAt",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "TenderProcedure_DeterminingSupplierTime",
                table: "Tenders");

            migrationBuilder.RenameColumn(
                name: "TenderProcedure_ProposalDate",
                table: "Tenders",
                newName: "Deadline");

            migrationBuilder.RenameColumn(
                name: "Customer_ResponsiblePerson",
                table: "Tenders",
                newName: "CustomerName");

            migrationBuilder.RenameColumn(
                name: "ContractPrice_StartPrice",
                table: "Tenders",
                newName: "Budget");
        }
    }
}
