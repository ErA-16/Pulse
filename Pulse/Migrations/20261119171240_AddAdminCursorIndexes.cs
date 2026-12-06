using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminCursorIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_order_events_order_created",
                table: "order_events");

            migrationBuilder.CreateIndex(
                name: "ix_riders_created",
                table: "riders",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_order_events_order_created",
                table: "order_events",
                columns: new[] { "OrderId", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_riders_created",
                table: "riders");

            migrationBuilder.DropIndex(
                name: "ix_order_events_order_created",
                table: "order_events");

            migrationBuilder.CreateIndex(
                name: "ix_order_events_order_created",
                table: "order_events",
                columns: new[] { "OrderId", "CreatedAt" });
        }
    }
}
