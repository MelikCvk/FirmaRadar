using System.Globalization;
using System.Security.Cryptography;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    // Yetki RequireLoginFilter'da: bu denetleyiciye yalnızca SuperAdmin girebilir
    public class SuperAdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly AuditService _audit;

        public SuperAdminController(AppDbContext context, AuditService audit)
        {
            _context = context;
            _audit = audit;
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

            ViewBag.NewDemos = _context.DemoRequests.Count(x => !x.IsHandled);

            // Süresi olmayan (null) kayıt en geç bitendir
            ViewBag.Ends = _context.TenantSubscriptions.AsNoTracking().Where(x => x.IsActive).ToList()
                .GroupBy(x => x.TenantId)
                .ToDictionary(g => g.Key, g => g.Any(x => x.EndsAt == null) ? null : g.Max(x => x.EndsAt));

            return View(_context.Tenants.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToList());
        }

        [HttpPost]
        public async Task<IActionResult> UpdateTenant(int id, string packageName, string? endsAt, bool isActive, string? companyName = null)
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

            companyName = companyName?.Trim();
            if (companyName?.Length > 200)
            {
                TempData["Error"] = "Firma adı en fazla 200 karakter olabilir.";
                return RedirectToAction("Index");
            }

            if (!string.IsNullOrEmpty(companyName)) tenant.CompanyName = companyName;
            tenant.PackageName = plan.PlanName;
            tenant.IsActive = isActive;

            var active = await _context.TenantSubscriptions.Where(x => x.TenantId == id && x.IsActive).ToListAsync();

            if (active.Count != 1 || active[0].SubscriptionPlanId != plan.Id || active[0].EndsAt?.Date != end?.Date)
            {
                active.ForEach(x => x.IsActive = false);
                _context.TenantSubscriptions.Add(new TenantSubscription { TenantId = id, SubscriptionPlanId = plan.Id, EndsAt = end });
            }

            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{tenant.CompanyName}: paket {plan.PlanName}, bitiş {end?.ToString("dd.MM.yyyy") ?? "süresiz"}, {(isActive ? "aktif" : "kapalı")}");
            TempData["Success"] = $"{tenant.CompanyName} güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ToggleTenant(int id)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(x => x.Id == id);

            if (tenant == null)
            {
                TempData["Error"] = "Müşteri bulunamadı.";
                return RedirectToAction("Index");
            }

            tenant.IsActive = !tenant.IsActive;
            await _context.SaveChangesAsync();

            var result = $"{tenant.CompanyName} {(tenant.IsActive ? "açıldı" : "kapatıldı")}";
            await _audit.WriteAsync(result);
            TempData["Success"] = result + ".";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateUser(int userId, string fullName, string email, bool isActive)
        {
            var user = await _context.AppUsers.FirstOrDefaultAsync(x => x.Id == userId && x.TenantId != null);
            fullName = (fullName ?? "").Trim();
            email = (email ?? "").Trim().ToLowerInvariant();

            string? error = user == null ? "Kullanıcı bulunamadı."
                : fullName.Length is 0 or > 150 ? "Ad soyad 1-150 karakter olmalı."
                : email.Length > 150 || !System.Net.Mail.MailAddress.TryCreate(email, out _) ? "E-posta adresi geçersiz."
                : await _context.AppUsers.AnyAsync(x => x.Id != userId && x.Email == email) ? "Bu e-posta başka bir hesapta kullanılıyor."
                : null;

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Index");
            }

            user!.FullName = fullName;
            user.Email = email;
            user.IsActive = isActive;
            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{email} kullanıcısı güncellendi, {(isActive ? "aktif" : "kapalı")}");
            TempData["Success"] = $"{email} güncellendi.";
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

            await _audit.WriteAsync($"{plan.PlanName} paketi güncellendi, fiyat {price:0.00} TL");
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

            await _audit.WriteAsync($"{user.Email} için geçici şifre oluşturuldu");
            TempData["Success"] = $"{user.Email} için geçici şifre: {password} (yalnızca şimdi görünür; müşteri girişten sonra değiştirmeli).";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult Settings([FromServices] SiteSettings settings)
        {
            ViewBag.CallbackUrl = $"{Request.Scheme}://{Request.Host}/odeme/bildirim";
            return View(settings);
        }

        [HttpPost]
        public async Task<IActionResult> Settings([FromServices] SiteSettings settings, IFormCollection form)
        {
            await settings.SaveAsync(_context, form.ToDictionary(x => x.Key, x => x.Value.ToString()));
            await _audit.WriteAsync("Site ayarları güncellendi");
            TempData["Success"] = "Ayarlar kaydedildi.";
            return RedirectToAction("Settings");
        }

        [HttpPost]
        public async Task<IActionResult> TestMail([FromServices] SiteSettings settings, [FromServices] EmailService email)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var to = await _context.AppUsers.Where(x => x.Id == userId).Select(x => x.Email).FirstAsync();

            if (settings.SystemMail is not { } mail)
                TempData["Error"] = "Önce SMTP bilgilerini kaydedin.";
            else
            {
                try
                {
                    await email.SendAsync(mail, EmailService.BuildSystemMessage(mail, to, "FirmaRadar deneme maili", "Sistem maili çalışıyor."));
                    TempData["Success"] = $"Deneme maili {to} adresine gönderildi.";
                }
                catch (Exception ex) { TempData["Error"] = "Mail gönderilemedi: " + Text.Cut(ex.Message, 300); }
            }

            return RedirectToAction("Settings");
        }

        public IActionResult Demos() => View(_context.DemoRequests.AsNoTracking().OrderBy(x => x.IsHandled).ThenByDescending(x => x.Id).Take(200).ToList());

        [HttpPost]
        public async Task<IActionResult> DemoHandled(int id)
        {
            await _context.DemoRequests.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsHandled, true));
            return RedirectToAction("Demos");
        }

        public IActionResult Logs()
        {
            ViewBag.Tenants = _context.Tenants.AsNoTracking().ToDictionary(x => x.Id, x => x.CompanyName);
            ViewBag.Errors = _context.ErrorLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(50).ToList();
            ViewBag.Orders = _context.PaymentOrders.AsNoTracking().OrderByDescending(x => x.Id).Take(50).ToList();
            return View(_context.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToList());
        }
    }
}
