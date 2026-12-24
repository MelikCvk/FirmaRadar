using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class HavaleCopPaket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Badge",
                table: "SubscriptionPlans",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPopular",
                table: "SubscriptionPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVisible",
                table: "SubscriptionPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "SubscriptionPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "PaymentOrders",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "Kart");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Leads",
                type: "TEXT",
                nullable: true);

            migrationBuilder.Sql("UPDATE SubscriptionPlans SET IsPopular = 1 WHERE PlanName = 'Pro'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Badge",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "IsPopular",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "IsVisible",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "PaymentOrders");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Leads");
        }
    }
}
