using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AutoAssignCancellationRuleVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE FUNCTION public.next_cancellation_rule_version()
                RETURNS integer
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    PERFORM pg_advisory_xact_lock(hashtext('pulse.cancellation_rules.version')::bigint);
                    RETURN COALESCE((SELECT MAX("Version") FROM public.cancellation_rules), 0) + 1;
                END;
                $$;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Version",
                table: "cancellation_rules",
                type: "integer",
                nullable: false,
                defaultValueSql: "public.next_cancellation_rule_version()",
                oldClrType: typeof(int),
                oldType: "integer");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "Version",
                table: "cancellation_rules",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValueSql: "public.next_cancellation_rule_version()");

            migrationBuilder.Sql(
                """
                DROP FUNCTION public.next_cancellation_rule_version();
                """);
        }
    }
}
