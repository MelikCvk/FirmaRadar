using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class MailTasarimi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BrandName",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ButtonText",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ButtonUrl",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Heading",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDesigned",
                table: "MailTemplates",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LogoUrl",
                table: "MailTemplates",
                type: "TEXT",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BrandName",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "ButtonText",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "ButtonUrl",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "Heading",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "IsDesigned",
                table: "MailTemplates");

            migrationBuilder.DropColumn(
                name: "LogoUrl",
                table: "MailTemplates");
        }
    }
}
