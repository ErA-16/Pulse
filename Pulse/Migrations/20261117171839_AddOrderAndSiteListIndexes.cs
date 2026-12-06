using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderAndSiteListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_sites_public_name",
                table: "sites",
                columns: new[] { "Name", "Id" },
                filter: "\"HospitalId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_hospital_created",
                table: "orders",
                columns: new[] { "HospitalId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_hospital_status_created",
                table: "orders",
                columns: new[] { "HospitalId", "Status", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_sites_public_name",
                table: "sites");

            migrationBuilder.DropIndex(
                name: "ix_orders_hospital_created",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_hospital_status_created",
                table: "orders");
        }
    }
}
