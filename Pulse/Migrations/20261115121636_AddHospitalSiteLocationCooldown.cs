using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddHospitalSiteLocationCooldown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LocationChangedAt",
                table: "sites",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.Sql("UPDATE sites SET \"LocationChangedAt\" = now() WHERE \"HospitalId\" IS NOT NULL AND \"LocationChangedAt\" IS NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "sites_hospital_location_changed_at",
                table: "sites",
                sql: "\"HospitalId\" IS NULL OR \"LocationChangedAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "sites_hospital_location_changed_at",
                table: "sites");

            migrationBuilder.DropColumn(
                name: "LocationChangedAt",
                table: "sites");
        }
    }
}
