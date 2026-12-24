using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class MailHataNedeni : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ErrorMessage",
                table: "EmailLogs",
                type: "TEXT",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ErrorMessage",
                table: "EmailLogs");
        }
    }
}
