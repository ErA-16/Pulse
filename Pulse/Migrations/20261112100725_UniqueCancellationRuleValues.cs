using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class UniqueCancellationRuleValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ux_cancellation_rules_values",
                table: "cancellation_rules",
                columns: new[] { "CancellationFeePercentBeforePickup", "CancellationMinimumFeeNgn", "CancellationFeePercentAfterPickup" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_cancellation_rules_values",
                table: "cancellation_rules");
        }
    }
}
