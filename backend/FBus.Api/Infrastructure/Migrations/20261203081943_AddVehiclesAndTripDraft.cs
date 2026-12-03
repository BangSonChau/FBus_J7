using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddVehiclesAndTripDraft : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "vehicle_label",
            table: "trips",
            type: "character varying(80)",
            maxLength: 80,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(50)",
            oldMaxLength: 50,
            oldNullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "vehicle_id",
            table: "trips",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "vehicles",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                license_plate = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                color = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                capacity = table.Column<int>(type: "integer", nullable: false),
                assigned_stop_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicles", x => x.id);
                table.CheckConstraint("ck_vehicles_capacity_positive", "capacity >= 1");
                table.ForeignKey(
                    name: "fk_vehicles_stops_assigned_stop_id",
                    column: x => x.assigned_stop_id,
                    principalTable: "stops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_trips_vehicle_id",
            table: "trips",
            column: "vehicle_id");

        migrationBuilder.CreateIndex(
            name: "ux_trips_active_slot_vehicle",
            table: "trips",
            columns: new[] { "service_date", "slot_key", "direction", "vehicle_id" },
            unique: true,
            filter: "status <> 'CANCELLED' AND vehicle_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_assigned_stop_id",
            table: "vehicles",
            column: "assigned_stop_id");

        migrationBuilder.CreateIndex(
            name: "ux_vehicles_license_plate",
            table: "vehicles",
            column: "license_plate",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_trips_vehicles_vehicle_id",
            table: "trips",
            column: "vehicle_id",
            principalTable: "vehicles",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_trips_vehicles_vehicle_id",
            table: "trips");

        migrationBuilder.DropTable(
            name: "vehicles");

        migrationBuilder.DropIndex(
            name: "ix_trips_vehicle_id",
            table: "trips");

        migrationBuilder.DropIndex(
            name: "ux_trips_active_slot_vehicle",
            table: "trips");

        migrationBuilder.DropColumn(
            name: "vehicle_id",
            table: "trips");

        migrationBuilder.AlterColumn<string>(
            name: "vehicle_label",
            table: "trips",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(80)",
            oldMaxLength: 80,
            oldNullable: true);
    }
}
