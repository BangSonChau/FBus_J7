using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddVehicleFuelAndSpeed : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "average_speed_kmh",
            table: "vehicles",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "fuel_consumption_liters_per_100km",
            table: "vehicles",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_vehicles_average_speed_positive",
            table: "vehicles",
            sql: "average_speed_kmh IS NULL OR average_speed_kmh > 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_vehicles_fuel_consumption_positive",
            table: "vehicles",
            sql: "fuel_consumption_liters_per_100km IS NULL OR fuel_consumption_liters_per_100km > 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_vehicles_average_speed_positive",
            table: "vehicles");

        migrationBuilder.DropCheckConstraint(
            name: "ck_vehicles_fuel_consumption_positive",
            table: "vehicles");

        migrationBuilder.DropColumn(
            name: "average_speed_kmh",
            table: "vehicles");

        migrationBuilder.DropColumn(
            name: "fuel_consumption_liters_per_100km",
            table: "vehicles");
    }
}
