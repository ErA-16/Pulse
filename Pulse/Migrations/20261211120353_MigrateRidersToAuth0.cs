using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class MigrateRidersToAuth0 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_riders_keycloak_user_id",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "KeycloakUserId",
                table: "riders");

            migrationBuilder.AddColumn<string>(
                name: "Auth0UserId",
                table: "riders",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE riders
                SET "Auth0UserId" = 'legacy:' || "Id"::text;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE riders
                ALTER COLUMN "Auth0UserId" SET NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "ux_riders_auth0_user_id",
                table: "riders",
                column: "Auth0UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_riders_auth0_user_id",
                table: "riders");

            migrationBuilder.DropColumn(
                name: "Auth0UserId",
                table: "riders");

            migrationBuilder.AddColumn<Guid>(
                name: "KeycloakUserId",
                table: "riders",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE riders
                SET "KeycloakUserId" = gen_random_uuid();
                """);

            migrationBuilder.Sql("""
                ALTER TABLE riders
                ALTER COLUMN "KeycloakUserId" SET NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "ux_riders_keycloak_user_id",
                table: "riders",
                column: "KeycloakUserId",
                unique: true);
        }
    }
}
