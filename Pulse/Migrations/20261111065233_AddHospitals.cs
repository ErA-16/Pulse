using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddHospitals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hospitals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OwnerEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hospitals", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "hospitals",
                columns: new[] { "Id", "CreatedAt", "Name", "OwnerEmail" },
                values: new object[] { new Guid("9f1c2a3b-4d5e-4f60-8a7b-1c2d3e4f5a6b"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "hospital1", "hospital1@gmail.com" });

            migrationBuilder.CreateIndex(
                name: "ux_hospitals_owner_email",
                table: "hospitals",
                column: "OwnerEmail",
                unique: true,
                filter: "\"OwnerEmail\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_orders_hospitals_HospitalId",
                table: "orders",
                column: "HospitalId",
                principalTable: "hospitals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_orders_hospitals_HospitalId",
                table: "orders");

            migrationBuilder.DropTable(
                name: "hospitals");
        }
    }
}
