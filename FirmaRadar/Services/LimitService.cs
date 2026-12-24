using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    public enum UsageKind { Search, Mail, Sms }

    public class LimitService
    {
        private readonly AppDbContext _context;

        public LimitService(AppDbContext context)
        {
            _context = context;
        }

        private static string Period => DateTime.Now.ToString("yyyyMM", System.Globalization.CultureInfo.InvariantCulture);

        public SubscriptionPlan? GetPlan(int? tenantId)
        {
            if (tenantId == null)
                return null;

            return (from t in _context.Tenants.AsNoTracking()
                    join p in _context.SubscriptionPlans.AsNoTracking() on t.PackageName equals p.PlanName
                    where t.Id == tenantId
                    select p).FirstOrDefault();
        }

        public bool CanAddLead(int? tenantId, string? role) => RemainingLeads(tenantId, role) > 0;

        public int RemainingLeads(int? tenantId, string? role)
        {
            if (role == "SuperAdmin")
                return int.MaxValue;

            var plan = GetPlan(tenantId);

            if (plan == null)
                return 0;

            if (plan.IsUnlimited)
                return int.MaxValue;

            return Math.Max(0, plan.LeadLimit - _context.Leads.Count(x => x.TenantId == tenantId));
        }

        public string GetLeadLimitMessage(int? tenantId)
        {
            var plan = GetPlan(tenantId);

            return plan == null
                ? "Paket bilgisi bulunamadı."
                : $"{plan.PlanName} paketinde en fazla {plan.LeadLimit} firma ekleyebilirsiniz.";
        }

        public static int LimitOf(SubscriptionPlan plan, UsageKind kind) => kind switch
        {
            // Google her aramayı ücretlendirir; sınırsız pakette de üst sınır vardır
            UsageKind.Search => plan.SearchLimit,
            UsageKind.Mail => plan.IsUnlimited ? int.MaxValue : plan.MailLimit,
            _ => plan.IsUnlimited ? int.MaxValue : plan.SmsLimit
        };

        public TenantUsage GetUsage(int tenantId)
        {
            var period = Period;
            return _context.TenantUsages.AsNoTracking().FirstOrDefault(x => x.TenantId == tenantId && x.Period == period)
                   ?? new TenantUsage { TenantId = tenantId, Period = period };
        }

        /// <summary>Kotadan düşer; hak yetmiyorsa hiçbir şey düşmez ve false döner. Aynı anda gelen istekler sınırı aşamaz.</summary>
        public async Task<bool> TryConsumeAsync(int? tenantId, UsageKind kind, int amount = 1)
        {
            // Müşterisi olmayan hesap yalnızca SuperAdmin'dir
            if (tenantId == null)
                return true;

            var plan = GetPlan(tenantId);

            if (plan == null)
                return false;

            var limit = LimitOf(plan, kind) - amount;
            var period = Period;

            try
            {
                await _context.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO TenantUsages (TenantId, Period, SearchCount, MailCount, SmsCount)
                    SELECT {tenantId}, {period}, 0, 0, 0 WHERE NOT EXISTS (SELECT 1 FROM TenantUsages WHERE TenantId = {tenantId} AND Period = {period})");
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // Aynı anda gelen başka bir istek satırı açtı
            }

            var row = _context.TenantUsages.Where(x => x.TenantId == tenantId && x.Period == period);

            var updated = kind switch
            {
                UsageKind.Search => await row.Where(x => x.SearchCount <= limit).ExecuteUpdateAsync(s => s.SetProperty(x => x.SearchCount, x => x.SearchCount + amount)),
                UsageKind.Mail => await row.Where(x => x.MailCount <= limit).ExecuteUpdateAsync(s => s.SetProperty(x => x.MailCount, x => x.MailCount + amount)),
                _ => await row.Where(x => x.SmsCount <= limit).ExecuteUpdateAsync(s => s.SetProperty(x => x.SmsCount, x => x.SmsCount + amount))
            };

            return updated == 1;
        }

        /// <summary>Gönderilemeyen mail/SMS'in hakkını geri verir.</summary>
        public async Task RefundAsync(int? tenantId, UsageKind kind)
        {
            var period = Period;
            var row = _context.TenantUsages.Where(x => x.TenantId == tenantId && x.Period == period);

            if (kind == UsageKind.Mail)
                await row.Where(x => x.MailCount > 0).ExecuteUpdateAsync(s => s.SetProperty(x => x.MailCount, x => x.MailCount - 1));
            else if (kind == UsageKind.Sms)
                await row.Where(x => x.SmsCount > 0).ExecuteUpdateAsync(s => s.SetProperty(x => x.SmsCount, x => x.SmsCount - 1));
        }

        /// <summary>Süresi biten müşteri sisteme girer ama yalnızca "süre doldu" sayfasını görür. Kaydı hiç olmayan süresizdir.</summary>
        public async Task<bool> IsExpiredAsync(int tenantId)
        {
            var ends = await _context.TenantSubscriptions.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive)
                .Select(x => x.EndsAt)
                .ToListAsync();

            return ends.Count > 0 && ends.All(x => x != null && x <= DateTime.Now);
        }
    }
}
