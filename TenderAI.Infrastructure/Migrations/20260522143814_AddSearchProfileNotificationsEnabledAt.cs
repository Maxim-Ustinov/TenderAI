using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TenderAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchProfileNotificationsEnabledAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NotificationsEnabledAt",
                table: "SearchProfiles",
                type: "timestamp with time zone",
                nullable: true);

            // Профили с уже включёнными уведомлениями получают отсечку на момент
            // миграции — иначе после деплоя NotificationJob не слал бы по ним
            // ничего (фильтр PublishedAt > NotificationsEnabledAt при null = пусто),
            // пока юзер не передёрнет тумблер.
            migrationBuilder.Sql(
                "UPDATE \"SearchProfiles\" SET \"NotificationsEnabledAt\" = NOW() " +
                "WHERE \"NotificationsEnabled\" = true;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotificationsEnabledAt",
                table: "SearchProfiles");
        }
    }
}
