using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddSampleTemperatureAndDecisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FlaggedAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFlagged",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "LatestTemperatureC",
                table: "orders",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SampleDecision",
                table: "orders",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SampleDecisionAt",
                table: "orders",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SampleDecisionReason",
                table: "orders",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "temperature_readings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemperatureC = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    IsFlagged = table.Column<bool>(type: "boolean", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ReadingId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_temperature_readings", x => x.Id);
                    table.CheckConstraint("temperature_readings_temperature_range", "\"TemperatureC\" >= -50 AND \"TemperatureC\" <= 50");
                    table.ForeignKey(
                        name: "FK_temperature_readings_orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_temperature_readings_riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_hospital_flagged_created",
                table: "orders",
                columns: new[] { "HospitalId", "IsFlagged", "CreatedAt", "Id" });

            migrationBuilder.AddCheckConstraint(
                name: "orders_sample_decision_flagged",
                table: "orders",
                sql: "\"SampleDecision\" = 'Pending' OR \"IsFlagged\" = TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "orders_sample_decision_timing",
                table: "orders",
                sql: "\"SampleDecision\" = 'Pending' OR \"SampleDecisionAt\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "orders_sample_decision_values",
                table: "orders",
                sql: "\"SampleDecision\" IN ('Pending', 'Accepted', 'Rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "orders_sample_rejection_reason",
                table: "orders",
                sql: "\"SampleDecision\" <> 'Rejected' OR (\"SampleDecisionReason\" IS NOT NULL AND LENGTH(TRIM(\"SampleDecisionReason\")) > 0)");

            migrationBuilder.CreateIndex(
                name: "ix_temperature_readings_order_recorded",
                table: "temperature_readings",
                columns: new[] { "OrderId", "RecordedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_temperature_readings_rider",
                table: "temperature_readings",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "ux_temperature_readings_reading_id",
                table: "temperature_readings",
                column: "ReadingId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "temperature_readings");

            migrationBuilder.DropIndex(
                name: "ix_orders_hospital_flagged_created",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_sample_decision_flagged",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_sample_decision_timing",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_sample_decision_values",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "orders_sample_rejection_reason",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "FlaggedAt",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "IsFlagged",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "LatestTemperatureC",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "SampleDecision",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "SampleDecisionAt",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "SampleDecisionReason",
                table: "orders");
        }
    }
}
