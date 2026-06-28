using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FirmaRadar.Migrations
{
    /// <inheritdoc />
    public partial class AddIndexesAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AppUser.Email → unique index
            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_Email",
                table: "AppUsers",
                column: "Email",
                unique: true);

            // Lead: duplicate google place check + tenant filter
            migrationBuilder.CreateIndex(
                name: "IX_Leads_TenantId_GooglePlaceId",
                table: "Leads",
                columns: new[] { "TenantId", "GooglePlaceId" });

            // Lead: status filter + dashboard counts
            migrationBuilder.CreateIndex(
                name: "IX_Leads_TenantId_Status",
                table: "Leads",
                columns: new[] { "TenantId", "Status" });

            // EmailLog: log ordering by lead + date
            migrationBuilder.CreateIndex(
                name: "IX_EmailLogs_LeadId_SentAt",
                table: "EmailLogs",
                columns: new[] { "LeadId", "SentAt" });

            // SmsLog: log ordering by lead + date
            migrationBuilder.CreateIndex(
                name: "IX_SmsLogs_LeadId_SentAt",
                table: "SmsLogs",
                columns: new[] { "LeadId", "SentAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_AppUsers_Email", table: "AppUsers");
            migrationBuilder.DropIndex(name: "IX_Leads_TenantId_GooglePlaceId", table: "Leads");
            migrationBuilder.DropIndex(name: "IX_Leads_TenantId_Status", table: "Leads");
            migrationBuilder.DropIndex(name: "IX_EmailLogs_LeadId_SentAt", table: "EmailLogs");
            migrationBuilder.DropIndex(name: "IX_SmsLogs_LeadId_SentAt", table: "SmsLogs");
        }
    }
}
