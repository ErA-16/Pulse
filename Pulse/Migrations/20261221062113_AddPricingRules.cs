using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddPricingRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION public.next_pricing_rule_version()
                RETURNS integer
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    PERFORM pg_advisory_xact_lock(hashtext('pulse.pricing_rules.version')::bigint);
                    RETURN COALESCE((SELECT MAX("Version") FROM public.pricing_rules), 0) + 1;
                END;
                $$;
                """);

            migrationBuilder.AddColumn<int>(
                name: "PricingRuleVersion",
                table: "orders",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "pricing_rules",
                columns: table => new
                {
                    Version = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "public.next_pricing_rule_version()"),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    BaseFeeNgn = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    FeePerKmNgn = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RoutineMultiplier = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    UrgentMultiplier = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    StatMultiplier = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    RoutineDeadlineMinutes = table.Column<int>(type: "integer", nullable: false),
                    UrgentDeadlineMinutes = table.Column<int>(type: "integer", nullable: false),
                    StatDeadlineMinutes = table.Column<int>(type: "integer", nullable: false),
                    TemperatureMinC = table.Column<decimal>(type: "numeric", nullable: false),
                    TemperatureMaxC = table.Column<decimal>(type: "numeric", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Notes = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pricing_rules", x => x.Version);
                    table.CheckConstraint("pricing_rules_base_fee_nonnegative", "\"BaseFeeNgn\" >= 0");
                    table.CheckConstraint("pricing_rules_fee_per_km_nonnegative", "\"FeePerKmNgn\" >= 0");
                    table.CheckConstraint("pricing_rules_routine_deadline_range", "\"RoutineDeadlineMinutes\" >= 1 AND \"RoutineDeadlineMinutes\" <= 2880");
                    table.CheckConstraint("pricing_rules_routine_multiplier_positive", "\"RoutineMultiplier\" > 0");
                    table.CheckConstraint("pricing_rules_stat_deadline_range", "\"StatDeadlineMinutes\" >= 1 AND \"StatDeadlineMinutes\" <= 2880");
                    table.CheckConstraint("pricing_rules_stat_multiplier_positive", "\"StatMultiplier\" > 0");
                    table.CheckConstraint("pricing_rules_temperature_range", "\"TemperatureMinC\" >= -50 AND \"TemperatureMaxC\" <= 50 AND \"TemperatureMinC\" < \"TemperatureMaxC\"");
                    table.CheckConstraint("pricing_rules_urgent_deadline_range", "\"UrgentDeadlineMinutes\" >= 1 AND \"UrgentDeadlineMinutes\" <= 2880");
                    table.CheckConstraint("pricing_rules_urgent_multiplier_positive", "\"UrgentMultiplier\" > 0");
                    table.CheckConstraint("pricing_rules_version_positive", "\"Version\" >= 1");
                });

            migrationBuilder.InsertData(
                table: "pricing_rules",
                columns: new[] { "Version", "BaseFeeNgn", "CreatedAt", "CreatedBy", "EffectiveFrom", "FeePerKmNgn", "Notes", "RoutineDeadlineMinutes", "RoutineMultiplier", "StatDeadlineMinutes", "StatMultiplier", "TemperatureMaxC", "TemperatureMinC", "UrgentDeadlineMinutes", "UrgentMultiplier" },
                values: new object[] { 1, 2000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 250m, null, 1440, 1.0m, 90, 2.0m, 8.0m, 2.0m, 240, 1.5m });

            migrationBuilder.CreateIndex(
                name: "IX_orders_PricingRuleVersion",
                table: "orders",
                column: "PricingRuleVersion");

            migrationBuilder.CreateIndex(
                name: "ux_pricing_rules_effective_from",
                table: "pricing_rules",
                column: "EffectiveFrom",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_orders_pricing_rules_PricingRuleVersion",
                table: "orders",
                column: "PricingRuleVersion",
                principalTable: "pricing_rules",
                principalColumn: "Version",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_orders_pricing_rules_PricingRuleVersion",
                table: "orders");

            migrationBuilder.DropTable(
                name: "pricing_rules");

            migrationBuilder.DropIndex(
                name: "IX_orders_PricingRuleVersion",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "PricingRuleVersion",
                table: "orders");

            migrationBuilder.Sql(
                """
                DROP FUNCTION IF EXISTS public.next_pricing_rule_version();
                """);
        }
    }
}
