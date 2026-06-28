using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class AddSectorOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SmsLogs_LeadId",
                table: "SmsLogs");

            migrationBuilder.DropIndex(
                name: "IX_Leads_TenantId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_EmailLogs_LeadId",
                table: "EmailLogs");

            migrationBuilder.CreateTable(
                name: "SectorOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SectorOptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SmsLogs_LeadId_SentAt",
                table: "SmsLogs",
                columns: new[] { "LeadId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_TenantId_GooglePlaceId",
                table: "Leads",
                columns: new[] { "TenantId", "GooglePlaceId" });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_TenantId_Status",
                table: "Leads",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EmailLogs_LeadId_SentAt",
                table: "EmailLogs",
                columns: new[] { "LeadId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_Email",
                table: "AppUsers",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SectorOptions");

            migrationBuilder.DropIndex(
                name: "IX_SmsLogs_LeadId_SentAt",
                table: "SmsLogs");

            migrationBuilder.DropIndex(
                name: "IX_Leads_TenantId_GooglePlaceId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_Leads_TenantId_Status",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_EmailLogs_LeadId_SentAt",
                table: "EmailLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppUsers_Email",
                table: "AppUsers");

            migrationBuilder.CreateIndex(
                name: "IX_SmsLogs_LeadId",
                table: "SmsLogs",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_TenantId",
                table: "Leads",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailLogs_LeadId",
                table: "EmailLogs",
                column: "LeadId");
        }
    }
}
