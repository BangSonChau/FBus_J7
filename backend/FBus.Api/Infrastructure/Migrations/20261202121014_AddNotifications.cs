using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "notifications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                related_trip_id = table.Column<Guid>(type: "uuid", nullable: true),
                related_booking_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_read = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
                table.ForeignKey(
                    name: "fk_notifications_bookings_related_booking_id",
                    column: x => x.related_booking_id,
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notifications_trips_related_trip_id",
                    column: x => x.related_trip_id,
                    principalTable: "trips",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notifications_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_created_at",
            table: "notifications",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_related_booking_id",
            table: "notifications",
            column: "related_booking_id");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_related_trip_id",
            table: "notifications",
            column: "related_trip_id");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_id",
            table: "notifications",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notifications");
    }
}
