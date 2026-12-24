using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    /// <summary>Önemli işlemlerin kaydı. Şifre ve anahtarlar açıklamaya yazılmaz.</summary>
    public class AuditService(AppDbContext db, IHttpContextAccessor accessor)
    {
        public async Task WriteAsync(string description, string? email = null, int? tenantId = null)
        {
            var http = accessor.HttpContext;
            var userId = http?.Session.GetInt32("UserId");

            db.AuditLogs.Add(new AuditLog
            {
                Description = Text.Cut(description, 500)!,
                UserEmail = email ?? db.AppUsers.Where(x => x.Id == userId).Select(x => x.Email).FirstOrDefault(),
                TenantId = tenantId ?? http?.Session.GetInt32("TenantId"),
                IpAddress = http?.Connection.RemoteIpAddress?.ToString()
            });
            await db.SaveChangesAsync();
        }
    }
}
