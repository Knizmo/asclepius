using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Asclepius.Data.Migrations
{
    /// <inheritdoc />
    public partial class LinkPatientToUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LinkedUserId",
                table: "Patients",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_LinkedUserId",
                table: "Patients",
                column: "LinkedUserId",
                unique: true,
                filter: "[LinkedUserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Patients_AspNetUsers_LinkedUserId",
                table: "Patients",
                column: "LinkedUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Patients_AspNetUsers_LinkedUserId",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_LinkedUserId",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "LinkedUserId",
                table: "Patients");
        }
    }
}
