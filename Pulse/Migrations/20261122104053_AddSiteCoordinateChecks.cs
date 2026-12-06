using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteCoordinateChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "sites_latitude_range",
                table: "sites",
                sql: "\"Latitude\" >= -90 AND \"Latitude\" <= 90");

            migrationBuilder.AddCheckConstraint(
                name: "sites_longitude_range",
                table: "sites",
                sql: "\"Longitude\" >= -180 AND \"Longitude\" <= 180");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "sites_latitude_range",
                table: "sites");

            migrationBuilder.DropCheckConstraint(
                name: "sites_longitude_range",
                table: "sites");
        }
    }
}
