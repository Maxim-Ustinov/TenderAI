using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserTokenVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // defaultValue=0: существующие JWT не имеют claim "tver", middleware
            // подставляет дефолт 0 — он совпадает с 0 в БД, поэтому уже залогиненные
            // пользователи НЕ выбрасываются на деплое. Single-session всё равно
            // работает: первый же новый Login делает TokenVersion++ (0→1) и
            // вытесняет старое устройство (его токен с tver=0 != 1 → 401).
            migrationBuilder.AddColumn<int>(
                name: "TokenVersion",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TokenVersion",
                table: "Users");
        }
    }
}
