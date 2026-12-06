using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddRiderLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "LastLatitude",
                table: "riders",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LastLongitude",
                table: "riders",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LocationUpdatedAt",
                table: "riders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "riders_latitude_range",
                table: "riders",
                sql: "\"LastLatitude\" IS NULL OR (\"LastLatitude\" >= -90 AND \"LastLatitude\" <= 90)");

            migrationBuilder.AddCheckConstraint(
                name: "riders_location_complete",
                table: "riders",
                sql: "(\"LastLatitude\" IS NULL AND \"LastLongitude\" IS NULL AND \"LocationUpdatedAt\" IS NULL) OR (\"LastLatitude\" IS NOT NULL AND \"LastLongitude\" IS NOT NULL AND \"LocationUpdatedAt\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "riders_longitude_range",
                table: "riders",
                sql: "\"LastLongitude\" IS NULL OR (\"LastLongitude\" >= -180 AND \"LastLongitude\" <= 180)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "riders_latitude_range",
                table: "riders");

            migrationBuilder.DropCheckConstraint(
                name: "riders_location_complete",
                table: "riders");

            migrationBuilder.DropCheckConstraint(
                name: "riders_longitude_range",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "LastLatitude",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "LastLongitude",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "LocationUpdatedAt",
                table: "riders");
        }
    }
}
