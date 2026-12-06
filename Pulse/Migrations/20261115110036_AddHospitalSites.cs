using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pulse.Migrations
{
    /// <inheritdoc />
    public partial class AddHospitalSites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "HospitalId",
                table: "sites",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_sites_hospital_id",
                table: "sites",
                column: "HospitalId",
                unique: true,
                filter: "\"HospitalId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_sites_hospitals_HospitalId",
                table: "sites",
                column: "HospitalId",
                principalTable: "hospitals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_sites_hospitals_HospitalId",
                table: "sites");

            migrationBuilder.DropIndex(
                name: "ux_sites_hospital_id",
                table: "sites");

            migrationBuilder.DropColumn(
                name: "HospitalId",
                table: "sites");
        }
    }
}
