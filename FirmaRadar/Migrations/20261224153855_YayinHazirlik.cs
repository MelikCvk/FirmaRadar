using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class YayinHazirlik : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ApiSecret",
                table: "TenantSmsSettings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(250)",
                oldMaxLength: 250,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ApiKey",
                table: "TenantSmsSettings",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(250)",
                oldMaxLength: 250,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SearchLimit",
                table: "SubscriptionPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Önceden kurulmuş paketler sıfır arama hakkıyla kalmasın
            migrationBuilder.Sql("UPDATE SubscriptionPlans SET SearchLimit = CASE PlanName WHEN 'Pro' THEN 500 WHEN 'Enterprise' THEN 2000 ELSE 100 END");

            migrationBuilder.AddColumn<DateTime>(
                name: "UnsubscribedAt",
                table: "Leads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantUsages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    SearchCount = table.Column<int>(type: "int", nullable: false),
                    MailCount = table.Column<int>(type: "int", nullable: false),
                    SmsCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantUsages_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantUsages_TenantId_Period",
                table: "TenantUsages",
                columns: new[] { "TenantId", "Period" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantUsages");

            migrationBuilder.DropColumn(
                name: "SearchLimit",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "UnsubscribedAt",
                table: "Leads");

            migrationBuilder.AlterColumn<string>(
                name: "ApiSecret",
                table: "TenantSmsSettings",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ApiKey",
                table: "TenantSmsSettings",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}
