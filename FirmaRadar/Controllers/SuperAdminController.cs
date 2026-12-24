using System.Globalization;
using System.Security.Cryptography;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    // Yetki RequireLoginFilter'da: bu denetleyiciye yalnızca SuperAdmin girebilir
    public class SuperAdminController : Controller
    {
        private readonly AppDbContext _context;

        public SuperAdminController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            ViewBag.TotalTenants = _context.Tenants.Count();
            ViewBag.TotalUsers = _context.AppUsers.Count();
            ViewBag.TotalLeads = _context.Leads.Count();
            ViewBag.TotalSms = _context.SmsLogs.Count();
            ViewBag.TotalEmails = _context.EmailLogs.Count();

            ViewBag.Plans = _context.SubscriptionPlans.AsNoTracking().OrderBy(x => x.MonthlyPrice).ToList();
            ViewBag.Users = _context.AppUsers.AsNoTracking().Where(x => x.TenantId != null).ToList().ToLookup(x => x.TenantId!.Value);
            ViewBag.LeadCounts = _context.Leads.Where(x => x.TenantId != null).GroupBy(x => x.TenantId!.Value)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionary(x => x.Key, x => x.Count);

            // Süresi olmayan (null) kayıt en geç bitendir
            ViewBag.Ends = _context.TenantSubscriptions.AsNoTracking().Where(x => x.IsActive).ToList()
                .GroupBy(x => x.TenantId)
                .ToDictionary(g => g.Key, g => g.Any(x => x.EndsAt == null) ? null : g.Max(x => x.EndsAt));

            return View(_context.Tenants.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToList());
        }

        [HttpPost]
        public async Task<IActionResult> UpdateTenant(int id, string packageName, string? endsAt, bool isActive)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(x => x.Id == id);
            var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(x => x.PlanName == packageName);

            if (tenant == null || plan == null)
            {
                TempData["Error"] = "Müşteri veya paket bulunamadı.";
                return RedirectToAction("Index");
            }

            DateTime? end = null;
            if (!string.IsNullOrWhiteSpace(endsAt))
            {
                if (!DateTime.TryParseExact(endsAt, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    TempData["Error"] = "Bitiş tarihi geçersiz.";
                    return RedirectToAction("Index");
                }
                // Seçilen gün dahil
                end = day.AddDays(1).AddSeconds(-1);
            }

            tenant.PackageName = plan.PlanName;
            tenant.IsActive = isActive;

            var active = await _context.TenantSubscriptions.Where(x => x.TenantId == id && x.IsActive).ToListAsync();

            if (active.Count != 1 || active[0].SubscriptionPlanId != plan.Id || active[0].EndsAt?.Date != end?.Date)
            {
                active.ForEach(x => x.IsActive = false);
                _context.TenantSubscriptions.Add(new TenantSubscription { TenantId = id, SubscriptionPlanId = plan.Id, EndsAt = end });
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = $"{tenant.CompanyName} güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdatePlan(int id, int leadLimit, int searchLimit, int mailLimit, int smsLimit, string monthlyPrice)
        {
            var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(x => x.Id == id);

            if (plan == null || !ModelState.IsValid || leadLimit < 0 || searchLimit < 0 || mailLimit < 0 || smsLimit < 0 ||
                !decimal.TryParse((monthlyPrice ?? "").Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price) ||
                price > 1_000_000)
            {
                TempData["Error"] = "Paket kaydedilemedi: sayıları kontrol edin.";
                return RedirectToAction("Index");
            }

            plan.LeadLimit = leadLimit;
            plan.SearchLimit = searchLimit;
            plan.MailLimit = mailLimit;
            plan.SmsLimit = smsLimit;
            plan.MonthlyPrice = price;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{plan.PlanName} paketi güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(int userId)
        {
            var user = await _context.AppUsers.FirstOrDefaultAsync(x => x.Id == userId && x.TenantId != null);

            if (user == null)
            {
                TempData["Error"] = "Kullanıcı bulunamadı.";
                return RedirectToAction("Index");
            }

            var password = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 12);
            user.PasswordHash = PasswordHelper.Hash(password);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{user.Email} için geçici şifre: {password} (yalnızca şimdi görünür; müşteri girişten sonra değiştirmeli).";
            return RedirectToAction("Index");
        }
    }
}
