using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderEventRuleVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RuleVersion",
                table: "order_events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "order_events_rule_version_positive",
                table: "order_events",
                sql: "\"RuleVersion\" IS NULL OR \"RuleVersion\" >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "order_events_rule_version_positive",
                table: "order_events");

            migrationBuilder.DropColumn(
                name: "RuleVersion",
                table: "order_events");
        }
    }
}
