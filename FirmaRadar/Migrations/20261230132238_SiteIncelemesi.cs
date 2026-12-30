using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class SiteIncelemesi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SiteCheckedAt",
                table: "Leads",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SiteFeatures",
                table: "Leads",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SiteState",
                table: "Leads",
                type: "TEXT",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SiteCheckedAt",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "SiteFeatures",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "SiteState",
                table: "Leads");
        }
    }
}
