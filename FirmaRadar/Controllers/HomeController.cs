using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LimitService _limits;
        private readonly SiteSettings _settings;

        public HomeController(AppDbContext context, LimitService limits, SiteSettings settings)
        {
            _context = context;
            _limits = limits;
            _settings = settings;
        }

        public IActionResult Index()
        {
            var isSuperAdmin = HttpContext.Session.GetString("Role") == "SuperAdmin";
            var tenantId = HttpContext.Session.GetInt32("TenantId");

            var leads = _context.Leads.AsNoTracking().AsQueryable();

            if (!isSuperAdmin)
                leads = leads.Where(x => x.TenantId == tenantId);

            var today = DateTime.Today;

            ViewBag.TotalLeads = leads.Count();
            ViewBag.NewLeads = leads.Count(x => x.Status == "Yeni");
            ViewBag.MailSent = leads.Count(x => x.Status == "Mail Atıldı");
            ViewBag.SmsSent = leads.Count(x => x.Status == "SMS Gönderildi");
            ViewBag.Customers = leads.Count(x => x.Status == "Müşteri Oldu");
            var month = new DateTime(today.Year, today.Month, 1);
            ViewBag.ThisMonthLeads = leads.Count(x => x.CreatedAt >= month);
            ViewBag.RecentLeads = leads.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(8).ToList();

            // Bugün: yönetici de yalnızca kendi eklediği firmaları takip eder
            var mine = _context.Leads.AsNoTracking().Where(x => x.TenantId == tenantId);
            var calls = Takip.Aranacaklar(mine);
            var reminders = Takip.Hatirlatilacaklar(mine);
            ViewBag.CallCount = calls.Count();
            ViewBag.Calls = calls.OrderBy(x => x.FollowUpAt ?? today).ThenBy(x => x.Id).Take(Takip.EnCok).ToList();
            ViewBag.ReminderCount = reminders.Count();
            ViewBag.Reminders = reminders.OrderBy(x => x.FollowUpAt).ThenBy(x => x.Id).Take(Takip.EnCok).ToList();

            var fresh = mine.Where(x => x.Status == "Yeni" && x.UnsubscribedAt == null);
            ViewBag.NewWithEmail = fresh.Where(x => x.Email != null && x.Email != "" && x.MailSkippedAt == null).Select(x => x.Email!.ToLower()).Distinct().Count();
            ViewBag.NewWithMobile = fresh.Where(x => (x.Email == null || x.Email == "") && x.WhatsAppAt == null && x.Phone != null && x.Phone != "")
                .Select(x => x.Phone).ToList().Select(Phone.ToMobile).Where(x => x != null).Distinct().Count();

            // Yöneticinin yazılmamış firmaları alan alan: tıklayınca o alanın hazır mesajlarına gidilir
            ViewBag.NewAreas = new List<(string Kod, string Ad, int Mail, int Wa)>();
            if (isSuperAdmin)
            {
                var byArea = fresh.ToList().ToLookup(FirmaAlani.Kod);
                ViewBag.NewAreas = FirmaAlani.Hepsi.Where(x => !FirmaAlani.Dikkat(x.Kod)).Select(x => (x.Kod, x.Ad,
                    Mail: byArea[x.Kod].Where(y => !string.IsNullOrEmpty(y.Email) && y.MailSkippedAt == null).Select(y => y.Email!.ToLower()).Distinct().Count(),
                    Wa: byArea[x.Kod].Where(y => string.IsNullOrEmpty(y.Email) && y.WhatsAppAt == null).Select(y => Phone.ToMobile(y.Phone)).Where(y => y != null).Distinct().Count()))
                    .Where(x => x.Mail + x.Wa > 0).ToList();
            }

            // Durumu sonradan değişen firma da sayılsın diye oran gönderim kaydından hesaplanır
            int total = ViewBag.TotalLeads;
            var mailed = leads.Count(l => _context.EmailLogs.Any(e => e.LeadId == l.Id && e.IsSuccess));
            ViewBag.MailSentRate = total == 0 ? 0 : (int)Math.Round(100.0 * mailed / total);

            if (!isSuperAdmin && tenantId.HasValue)
            {
                ViewBag.Plan = _limits.GetPlan(tenantId);
                ViewBag.Usage = _limits.GetUsage(tenantId.Value);
                ViewBag.EndsAt = _limits.EndsAt(tenantId.Value);
            }

            return View();
        }

        public IActionResult Privacy() => View(_settings);
        public IActionResult Terms() => View(_settings);
        public IActionResult Sales() => View(_settings);

        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Error(int? code, [FromServices] ILogger<HomeController> logger)
        {
            if (HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>() is { } failure)
            {
                try
                {
                    // Hatayı doğuran yarım değişiklikler kaydedilmesin
                    _context.ChangeTracker.Clear();
                    _context.ErrorLogs.Add(new Models.ErrorLog
                    {
                        Path = Helpers.Text.Cut(failure.Path, 300)!,
                        Message = Helpers.Text.Cut(failure.Error.Message, 500)!,
                        Detail = failure.Error.ToString(),
                        TenantId = HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.ISessionFeature>()?.Session.GetInt32("TenantId")
                    });
                    await _context.SaveChangesAsync();
                }
                catch (Exception ex) { logger.LogError(ex, "Hata kaydı yazılamadı"); }
            }

            ViewBag.Code = code;
            return View();
        }
    }
}
