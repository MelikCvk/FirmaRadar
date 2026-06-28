using FirmaRadar.Data;

namespace FirmaRadar.Services
{
    public class LimitService
    {
        private readonly AppDbContext _context;

        public LimitService(AppDbContext context)
        {
            _context = context;
        }

        public bool CanAddLead(int? tenantId, string? role)
        {
            if (role == "SuperAdmin")
                return true;

            if (tenantId == null)
                return false;

            var tenant = _context.Tenants.FirstOrDefault(x => x.Id == tenantId);

            if (tenant == null)
                return false;

            var plan = _context.SubscriptionPlans
                .FirstOrDefault(x => x.PlanName == tenant.PackageName);

            if (plan == null)
                return false;

            if (plan.IsUnlimited)
                return true;

            var currentLeadCount = _context.Leads.Count(x => x.TenantId == tenantId);

            return currentLeadCount < plan.LeadLimit;
        }

        public string GetLeadLimitMessage(int? tenantId)
        {
            if (tenantId == null)
                return "Paket bilgisi bulunamadı.";

            var tenant = _context.Tenants.FirstOrDefault(x => x.Id == tenantId);

            if (tenant == null)
                return "Müşteri hesabı bulunamadı.";

            var plan = _context.SubscriptionPlans
                .FirstOrDefault(x => x.PlanName == tenant.PackageName);

            if (plan == null)
                return "Paket bulunamadı.";

            return $"{tenant.PackageName} paketinde maksimum {plan.LeadLimit} firma ekleyebilirsiniz.";
        }
    }
}