using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddDispatchRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastOfferedAt",
                table: "riders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastDispatchAttemptAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_riders_available_last_offered",
                table: "riders",
                columns: new[] { "IsAvailable", "LastOfferedAt" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_last_dispatch",
                table: "orders",
                columns: new[] { "Status", "LastDispatchAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "ux_orders_active_rider",
                table: "orders",
                column: "AssignedRiderId",
                unique: true,
                filter: "\"AssignedRiderId\" IS NOT NULL AND \"Status\" IN ('Accepted', 'PickedUp', 'InTransit', 'CancelRequested', 'SlaBreached')");

            migrationBuilder.CreateIndex(
                name: "ux_offers_order_open",
                table: "offers",
                column: "OrderId",
                unique: true,
                filter: "\"Status\" = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ux_offers_rider_open",
                table: "offers",
                column: "RiderId",
                unique: true,
                filter: "\"Status\" = 'Open'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_riders_available_last_offered",
                table: "riders");

            migrationBuilder.DropIndex(
                name: "ix_orders_status_last_dispatch",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ux_orders_active_rider",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ux_offers_order_open",
                table: "offers");

            migrationBuilder.DropIndex(
                name: "ux_offers_rider_open",
                table: "offers");

            migrationBuilder.DropColumn(
                name: "LastOfferedAt",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "LastDispatchAttemptAt",
                table: "orders");
        }
    }
}
