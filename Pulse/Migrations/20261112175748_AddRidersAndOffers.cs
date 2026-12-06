using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddRidersAndOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "riders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KeycloakUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PhoneNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsAvailable = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_riders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offers", x => x.Id);
                    table.CheckConstraint("offers_expires_after_created", "\"ExpiresAt\" > \"CreatedAt\"");
                    table.CheckConstraint("offers_status_valid", "\"Status\" IN ('Open', 'Accepted', 'Declined', 'Expired', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_offers_orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_offers_riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_assigned_rider",
                table: "orders",
                column: "AssignedRiderId");

            migrationBuilder.CreateIndex(
                name: "ix_offers_order_status",
                table: "offers",
                columns: new[] { "OrderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "ix_offers_rider_status_expires",
                table: "offers",
                columns: new[] { "RiderId", "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "ix_offers_status_expires",
                table: "offers",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "ux_offers_order_accepted",
                table: "offers",
                column: "OrderId",
                unique: true,
                filter: "\"Status\" = 'Accepted'");

            migrationBuilder.CreateIndex(
                name: "ux_riders_keycloak_user_id",
                table: "riders",
                column: "KeycloakUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_riders_phone_number",
                table: "riders",
                column: "PhoneNumber",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_orders_riders_AssignedRiderId",
                table: "orders",
                column: "AssignedRiderId",
                principalTable: "riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_orders_riders_AssignedRiderId",
                table: "orders");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.DropTable(
                name: "riders");

            migrationBuilder.DropIndex(
                name: "ix_orders_assigned_rider",
                table: "orders");
        }
    }
}
