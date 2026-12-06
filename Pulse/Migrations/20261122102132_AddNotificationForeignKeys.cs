using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_notifications_offer_id",
                table: "notifications",
                column: "OfferId");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_order_id",
                table: "notifications",
                column: "OrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_notifications_offers_OfferId",
                table: "notifications",
                column: "OfferId",
                principalTable: "offers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_notifications_orders_OrderId",
                table: "notifications",
                column: "OrderId",
                principalTable: "orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_notifications_outbox_messages_SourceOutboxMessageId",
                table: "notifications",
                column: "SourceOutboxMessageId",
                principalTable: "outbox_messages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_notifications_offers_OfferId",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_notifications_orders_OrderId",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_notifications_outbox_messages_SourceOutboxMessageId",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_offer_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_order_id",
                table: "notifications");
        }
    }
}
