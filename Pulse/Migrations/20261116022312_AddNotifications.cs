using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NotifiedAt",
                table: "outbox_messages",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.Sql("UPDATE outbox_messages SET \"NotifiedAt\" = now() WHERE \"NotifiedAt\" IS NULL;");

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceOutboxMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    OfferId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Body = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    EmailAddress = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    EmailStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EmailAttempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    EmailNextAttemptAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    EmailSentAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    EmailLastError = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.Id);
                    table.CheckConstraint("notifications_email_address_required", "\"EmailStatus\" = 'NotRequired' OR \"EmailAddress\" IS NOT NULL");
                    table.CheckConstraint("notifications_email_attempts_nonnegative", "\"EmailAttempts\" >= 0");
                    table.CheckConstraint("notifications_email_status_valid", "\"EmailStatus\" IN ('NotRequired', 'Pending', 'Sent', 'Failed')");
                    table.CheckConstraint("notifications_recipient_type_valid", "\"RecipientType\" IN ('Hospital', 'Rider')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_unnotified",
                table: "outbox_messages",
                columns: new[] { "NotifiedAt", "OccurredAt", "Id" },
                filter: "\"NotifiedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_email_due",
                table: "notifications",
                columns: new[] { "EmailStatus", "EmailNextAttemptAt" },
                filter: "\"EmailStatus\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_created",
                table: "notifications",
                columns: new[] { "RecipientType", "RecipientId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_unread",
                table: "notifications",
                columns: new[] { "RecipientType", "RecipientId", "ReadAt", "CreatedAt", "Id" },
                filter: "\"ReadAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_notifications_source_recipient",
                table: "notifications",
                columns: new[] { "SourceOutboxMessageId", "RecipientType", "RecipientId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_unnotified",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "NotifiedAt",
                table: "outbox_messages");
        }
    }
}
