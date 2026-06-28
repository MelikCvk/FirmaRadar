using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantToMailTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TenantId",
                table: "MailTemplates",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MailTemplates_TenantId",
                table: "MailTemplates",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_MailTemplates_Tenants_TenantId",
                table: "MailTemplates",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MailTemplates_Tenants_TenantId",
                table: "MailTemplates");

            migrationBuilder.DropIndex(
                name: "IX_MailTemplates_TenantId",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "MailTemplates");
        }
    }
}
