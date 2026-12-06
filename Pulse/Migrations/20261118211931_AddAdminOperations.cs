using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_cancellation_rules_values",
                table: "cancellation_rules");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                table: "riders",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "riders",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "riders",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "riders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                table: "riders",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.Sql("UPDATE riders SET \"ApprovalStatus\" = 'Approved', \"ReviewedAt\" = \"CreatedAt\", \"ReviewedBy\" = 'system', \"RejectionReason\" = NULL WHERE \"ApprovalStatus\" = 'Pending';");

            migrationBuilder.CreateIndex(
                name: "ix_riders_approval_created",
                table: "riders",
                columns: new[] { "ApprovalStatus", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ux_riders_email",
                table: "riders",
                column: "Email",
                unique: true,
                filter: "\"Email\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "riders_approval_review",
                table: "riders",
                sql: "(\"ApprovalStatus\" = 'Pending' AND \"ReviewedAt\" IS NULL AND \"ReviewedBy\" IS NULL AND \"RejectionReason\" IS NULL) OR (\"ApprovalStatus\" = 'Approved' AND \"ReviewedAt\" IS NOT NULL AND \"ReviewedBy\" IS NOT NULL AND \"RejectionReason\" IS NULL) OR (\"ApprovalStatus\" = 'Rejected' AND \"ReviewedAt\" IS NOT NULL AND \"ReviewedBy\" IS NOT NULL AND \"RejectionReason\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "riders_available_requires_approval",
                table: "riders",
                sql: "\"ApprovalStatus\" = 'Approved' OR \"IsAvailable\" = false");

            migrationBuilder.CreateIndex(
                name: "ix_orders_created",
                table: "orders",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_created",
                table: "orders",
                columns: new[] { "Status", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_riders_approval_created",
                table: "riders");

            migrationBuilder.DropIndex(
                name: "ux_riders_email",
                table: "riders");

            migrationBuilder.DropCheckConstraint(
                name: "riders_approval_review",
                table: "riders");

            migrationBuilder.DropCheckConstraint(
                name: "riders_available_requires_approval",
                table: "riders");

            migrationBuilder.DropIndex(
                name: "ix_orders_created",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_status_created",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "riders");

            migrationBuilder.CreateIndex(
                name: "ux_cancellation_rules_values",
                table: "cancellation_rules",
                columns: new[] { "CancellationFeePercentBeforePickup", "CancellationMinimumFeeNgn", "CancellationFeePercentAfterPickup" },
                unique: true);
        }
    }
}
