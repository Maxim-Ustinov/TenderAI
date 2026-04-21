using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderExternalIdUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_savedTenders_Tenders_TenderId",
                table: "savedTenders");

            migrationBuilder.DropForeignKey(
                name: "FK_savedTenders_Users_UserId",
                table: "savedTenders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_savedTenders",
                table: "savedTenders");

            migrationBuilder.RenameTable(
                name: "savedTenders",
                newName: "SavedTenders");

            migrationBuilder.RenameIndex(
                name: "IX_savedTenders_UserId",
                table: "SavedTenders",
                newName: "IX_SavedTenders_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_savedTenders_TenderId",
                table: "SavedTenders",
                newName: "IX_SavedTenders_TenderId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SavedTenders",
                table: "SavedTenders",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SavedTenders_Tenders_TenderId",
                table: "SavedTenders",
                column: "TenderId",
                principalTable: "Tenders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SavedTenders_Users_UserId",
                table: "SavedTenders",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SavedTenders_Tenders_TenderId",
                table: "SavedTenders");

            migrationBuilder.DropForeignKey(
                name: "FK_SavedTenders_Users_UserId",
                table: "SavedTenders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SavedTenders",
                table: "SavedTenders");

            migrationBuilder.RenameTable(
                name: "SavedTenders",
                newName: "savedTenders");

            migrationBuilder.RenameIndex(
                name: "IX_SavedTenders_UserId",
                table: "savedTenders",
                newName: "IX_savedTenders_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_SavedTenders_TenderId",
                table: "savedTenders",
                newName: "IX_savedTenders_TenderId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_savedTenders",
                table: "savedTenders",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_savedTenders_Tenders_TenderId",
                table: "savedTenders",
                column: "TenderId",
                principalTable: "Tenders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_savedTenders_Users_UserId",
                table: "savedTenders",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
