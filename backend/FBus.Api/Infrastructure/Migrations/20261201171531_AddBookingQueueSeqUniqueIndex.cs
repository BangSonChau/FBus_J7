using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddBookingQueueSeqUniqueIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ux_bookings_trip_queue_seq",
            table: "bookings",
            columns: new[] { "trip_id", "queue_seq" },
            unique: true,
            filter: "queue_seq IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_bookings_trip_queue_seq",
            table: "bookings");
    }
}
