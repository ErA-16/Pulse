using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderDeliveryTiming : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptedAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InTransitAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PickedUpAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE orders o
                SET "AcceptedAt" = (
                        SELECT MIN(e."CreatedAt")
                        FROM order_events e
                        WHERE e."OrderId" = o."Id" AND e."ToStatus" = 'Accepted'
                    ),
                    "PickedUpAt" = (
                        SELECT MIN(e."CreatedAt")
                        FROM order_events e
                        WHERE e."OrderId" = o."Id" AND e."ToStatus" = 'PickedUp'
                    ),
                    "InTransitAt" = (
                        SELECT MIN(e."CreatedAt")
                        FROM order_events e
                        WHERE e."OrderId" = o."Id" AND e."ToStatus" = 'InTransit'
                    ),
                    "CompletedAt" = (
                        SELECT MIN(e."CreatedAt")
                        FROM order_events e
                        WHERE e."OrderId" = o."Id"
                            AND e."ToStatus" IN ('Delivered', 'DeliveryFailed', 'Cancelled')
                    );
                """);

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_accepted_at_required",
                table: "orders",
                sql: "\"Status\" NOT IN ('Accepted', 'PickedUp', 'InTransit', 'Delivered', 'DeliveryFailed', 'CancelRequested') OR \"AcceptedAt\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_accepted_no_later",
                table: "orders",
                sql: "\"Status\" <> 'Accepted' OR (\"PickedUpAt\" IS NULL AND \"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_completed_at",
                table: "orders",
                sql: "(\"Status\" IN ('Delivered', 'DeliveryFailed', 'Cancelled') AND \"CompletedAt\" IS NOT NULL) OR (\"Status\" NOT IN ('Delivered', 'DeliveryFailed', 'Cancelled') AND \"CompletedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_in_transit_at_required",
                table: "orders",
                sql: "\"Status\" NOT IN ('InTransit', 'Delivered') OR \"InTransitAt\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_pending_offered_none",
                table: "orders",
                sql: "\"Status\" NOT IN ('Pending', 'Offered') OR (\"AcceptedAt\" IS NULL AND \"PickedUpAt\" IS NULL AND \"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_picked_up_at_required",
                table: "orders",
                sql: "\"Status\" NOT IN ('PickedUp', 'InTransit', 'Delivered', 'DeliveryFailed', 'CancelRequested') OR \"PickedUpAt\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_picked_up_no_later",
                table: "orders",
                sql: "\"Status\" <> 'PickedUp' OR (\"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "orders_timing_sequence",
                table: "orders",
                sql: "(\"PickedUpAt\" IS NULL OR \"AcceptedAt\" IS NOT NULL) AND (\"InTransitAt\" IS NULL OR \"PickedUpAt\" IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_accepted_at_required",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_accepted_no_later",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_completed_at",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_in_transit_at_required",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_pending_offered_none",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_picked_up_at_required",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_picked_up_no_later",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_timing_sequence",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "InTransitAt",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "PickedUpAt",
                table: "orders");
        }
    }
}
