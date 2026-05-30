using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerAdvancedAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AdvancedAnalyticsCalculatedAt",
                table: "CustomerProfileStats",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdvancedAnalyticsJson",
                table: "CustomerProfileStats",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdvancedAnalyticsVersion",
                table: "CustomerProfileStats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerProfileStats_AdvancedAnalyticsCalculatedAt",
                table: "CustomerProfileStats",
                column: "AdvancedAnalyticsCalculatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerProfileStats_AdvancedAnalyticsCalculatedAt",
                table: "CustomerProfileStats");

            migrationBuilder.DropColumn(
                name: "AdvancedAnalyticsCalculatedAt",
                table: "CustomerProfileStats");

            migrationBuilder.DropColumn(
                name: "AdvancedAnalyticsJson",
                table: "CustomerProfileStats");

            migrationBuilder.DropColumn(
                name: "AdvancedAnalyticsVersion",
                table: "CustomerProfileStats");
        }
    }
}
