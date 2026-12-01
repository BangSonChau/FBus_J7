using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261201_InitialSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "stops",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                address = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                is_campus = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stops", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                google_subject = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                student_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                booking_banned_until = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "trips",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                trip_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                service_date = table.Column<DateOnly>(type: "date", nullable: false),
                slot_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                origin_stop_id = table.Column<Guid>(type: "uuid", nullable: false),
                destination_stop_id = table.Column<Guid>(type: "uuid", nullable: false),
                departure_time = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                capacity = table.Column<int>(type: "integer", nullable: false),
                available_seats = table.Column<int>(type: "integer", nullable: false),
                next_queue_seq = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                vehicle_label = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "OPEN"),
                reminder_sent_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_trips", x => x.id);
                table.CheckConstraint("ck_trips_available_seats_range", "available_seats >= 0 AND available_seats <= capacity");
                table.CheckConstraint("ck_trips_capacity_positive", "capacity >= 1");
                table.CheckConstraint("ck_trips_distinct_stops", "origin_stop_id <> destination_stop_id");
                table.ForeignKey(
                    name: "fk_trips_stops_destination_stop_id",
                    column: x => x.destination_stop_id,
                    principalTable: "stops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trips_stops_origin_stop_id",
                    column: x => x.origin_stop_id,
                    principalTable: "stops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trips_users_created_by",
                    column: x => x.created_by,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                trip_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_date = table.Column<DateOnly>(type: "date", nullable: false),
                slot_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                queue_seq = table.Column<int>(type: "integer", nullable: true),
                boarded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                checked_by = table.Column<Guid>(type: "uuid", nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bookings", x => x.id);
                table.ForeignKey(
                    name: "fk_bookings_trips_trip_id",
                    column: x => x.trip_id,
                    principalTable: "trips",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_bookings_users_checked_by",
                    column: x => x.checked_by,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_bookings_users_student_id",
                    column: x => x.student_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "stops",
            columns: new[] { "id", "address", "code", "is_active", "is_campus", "name" },
            values: new object[] { new Guid("11111111-1111-1111-1111-111111111101"), "Lô E2a-7, Đường D1, Khu Công nghệ cao, TP. Thủ Đức, TP.HCM", "FPTU_HCM", true, true, "Đại học FPT TP.HCM" });

        migrationBuilder.InsertData(
            table: "stops",
            columns: new[] { "id", "address", "code", "is_active", "name" },
            values: new object[,]
            {
                { new Guid("11111111-1111-1111-1111-111111111102"), "Cổng Vinhomes Grand Park, Nguyễn Xiển, TP. Thủ Đức, TP.HCM", "VINHOMES", true, "Vinhomes Grand Park" },
                { new Guid("11111111-1111-1111-1111-111111111103"), "Cổng chính KTX Khu B ĐHQG TP.HCM, TP. Thủ Đức, TP.HCM", "KTX_DHQG", true, "KTX ĐHQG TP.HCM" },
                { new Guid("11111111-1111-1111-1111-111111111104"), "450-451 Lê Văn Việt, Tăng Nhơn Phú A, TP. Thủ Đức, TP.HCM", "DH_GTVT", true, "ĐH Giao thông Vận tải (Phân hiệu TP.HCM)" }
            });

        migrationBuilder.CreateIndex(
            name: "ix_bookings_checked_by",
            table: "bookings",
            column: "checked_by");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_status",
            table: "bookings",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_student_id",
            table: "bookings",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_trip_id",
            table: "bookings",
            column: "trip_id");

        migrationBuilder.CreateIndex(
            name: "ux_bookings_active_slot",
            table: "bookings",
            columns: new[] { "student_id", "service_date", "slot_key", "direction" },
            unique: true,
            filter: "status IN ('CONFIRMED', 'WAITLISTED')");

        migrationBuilder.CreateIndex(
            name: "ix_stops_code",
            table: "stops",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_trips_created_by",
            table: "trips",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "ix_trips_departure_time",
            table: "trips",
            column: "departure_time");

        migrationBuilder.CreateIndex(
            name: "ix_trips_destination_stop_id",
            table: "trips",
            column: "destination_stop_id");

        migrationBuilder.CreateIndex(
            name: "ix_trips_origin_stop_id",
            table: "trips",
            column: "origin_stop_id");

        migrationBuilder.CreateIndex(
            name: "ix_trips_service_date",
            table: "trips",
            column: "service_date");

        migrationBuilder.CreateIndex(
            name: "ix_trips_slot_key",
            table: "trips",
            column: "slot_key");

        migrationBuilder.CreateIndex(
            name: "ix_trips_trip_code",
            table: "trips",
            column: "trip_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_email",
            table: "users",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_google_subject",
            table: "users",
            column: "google_subject",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_student_code",
            table: "users",
            column: "student_code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "bookings");

        migrationBuilder.DropTable(
            name: "trips");

        migrationBuilder.DropTable(
            name: "stops");

        migrationBuilder.DropTable(
            name: "users");
    }
}
