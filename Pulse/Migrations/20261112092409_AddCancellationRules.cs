using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddCancellationRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cancellation_rules",
                columns: table => new
                {
                    Version = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CancellationFeePercentBeforePickup = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CancellationMinimumFeeNgn = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CancellationFeePercentAfterPickup = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Notes = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cancellation_rules", x => x.Version);
                    table.CheckConstraint("cancellation_rules_after_pickup_percent_range", "\"CancellationFeePercentAfterPickup\" >= 0 AND \"CancellationFeePercentAfterPickup\" <= 100");
                    table.CheckConstraint("cancellation_rules_before_pickup_percent_range", "\"CancellationFeePercentBeforePickup\" >= 0 AND \"CancellationFeePercentBeforePickup\" <= 100");
                    table.CheckConstraint("cancellation_rules_minimum_nonnegative", "\"CancellationMinimumFeeNgn\" >= 0");
                    table.CheckConstraint("cancellation_rules_version_positive", "\"Version\" >= 1");
                });

            migrationBuilder.InsertData(
                table: "cancellation_rules",
                columns: new[] { "Version", "CancellationFeePercentAfterPickup", "CancellationFeePercentBeforePickup", "CancellationMinimumFeeNgn", "CreatedAt", "CreatedBy", "EffectiveFrom", "Notes" },
                values: new object[] { 1, 50m, 15m, 1000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });

            migrationBuilder.CreateIndex(
                name: "IX_order_events_RuleVersion",
                table: "order_events",
                column: "RuleVersion");

            migrationBuilder.CreateIndex(
                name: "ux_cancellation_rules_effective_from",
                table: "cancellation_rules",
                column: "EffectiveFrom",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_order_events_cancellation_rules_RuleVersion",
                table: "order_events",
                column: "RuleVersion",
                principalTable: "cancellation_rules",
                principalColumn: "Version",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_order_events_cancellation_rules_RuleVersion",
                table: "order_events");

            migrationBuilder.DropTable(
                name: "cancellation_rules");

            migrationBuilder.DropIndex(
                name: "IX_order_events_RuleVersion",
                table: "order_events");
        }
    }
}
