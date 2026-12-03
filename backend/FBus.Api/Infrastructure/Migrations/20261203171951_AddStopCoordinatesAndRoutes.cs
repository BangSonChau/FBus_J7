using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FBus.Api.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddStopCoordinatesAndRoutes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "latitude",
            table: "stops",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "longitude",
            table: "stops",
            type: "double precision",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "stop_routes",
            columns: table => new
            {
                stop_id = table.Column<Guid>(type: "uuid", nullable: false),
                distance_meters = table.Column<int>(type: "integer", nullable: false),
                duration_seconds = table.Column<int>(type: "integer", nullable: false),
                geometry = table.Column<string>(type: "text", nullable: false),
                source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                computed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stop_routes", x => x.stop_id);
                table.ForeignKey(
                    name: "fk_stop_routes_stops_stop_id",
                    column: x => x.stop_id,
                    principalTable: "stops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.UpdateData(
            table: "stops",
            keyColumn: "id",
            keyValue: new Guid("11111111-1111-1111-1111-111111111101"),
            columns: new[] { "latitude", "longitude" },
            values: new object[] { null, null });

        migrationBuilder.UpdateData(
            table: "stops",
            keyColumn: "id",
            keyValue: new Guid("11111111-1111-1111-1111-111111111102"),
            columns: new[] { "latitude", "longitude" },
            values: new object[] { null, null });

        migrationBuilder.UpdateData(
            table: "stops",
            keyColumn: "id",
            keyValue: new Guid("11111111-1111-1111-1111-111111111103"),
            columns: new[] { "latitude", "longitude" },
            values: new object[] { null, null });

        migrationBuilder.UpdateData(
            table: "stops",
            keyColumn: "id",
            keyValue: new Guid("11111111-1111-1111-1111-111111111104"),
            columns: new[] { "latitude", "longitude" },
            values: new object[] { null, null });

        migrationBuilder.AddCheckConstraint(
            name: "ck_stops_coordinates_pair",
            table: "stops",
            sql: "(latitude IS NULL) = (longitude IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stops_latitude_range",
            table: "stops",
            sql: "latitude IS NULL OR (latitude >= -90 AND latitude <= 90)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stops_longitude_range",
            table: "stops",
            sql: "longitude IS NULL OR (longitude >= -180 AND longitude <= 180)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "stop_routes");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stops_coordinates_pair",
            table: "stops");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stops_latitude_range",
            table: "stops");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stops_longitude_range",
            table: "stops");

        migrationBuilder.DropColumn(
            name: "latitude",
            table: "stops");

        migrationBuilder.DropColumn(
            name: "longitude",
            table: "stops");
    }
}
