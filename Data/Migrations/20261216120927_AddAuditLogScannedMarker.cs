using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Asclepius.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogScannedMarker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsScanned",
                table: "AuditLogs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScannedAt",
                table: "AuditLogs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_IsScanned",
                table: "AuditLogs",
                column: "IsScanned");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_IsScanned",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "IsScanned",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "ScannedAt",
                table: "AuditLogs");
        }
    }
}
