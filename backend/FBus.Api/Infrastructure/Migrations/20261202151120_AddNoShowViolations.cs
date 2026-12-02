using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddNoShowViolations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "no_show_violations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_no_show_violations", x => x.id);
                table.ForeignKey(
                    name: "fk_no_show_violations_bookings_booking_id",
                    column: x => x.booking_id,
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_no_show_violations_trips_trip_id",
                    column: x => x.trip_id,
                    principalTable: "trips",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_no_show_violations_users_student_id",
                    column: x => x.student_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_no_show_violations_booking_id",
            table: "no_show_violations",
            column: "booking_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_no_show_violations_occurred_at",
            table: "no_show_violations",
            column: "occurred_at");

        migrationBuilder.CreateIndex(
            name: "ix_no_show_violations_student_id",
            table: "no_show_violations",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_no_show_violations_trip_id",
            table: "no_show_violations",
            column: "trip_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "no_show_violations");
    }
}
