using FirmaRadar.Data;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LimitService _limits;
        private readonly IConfiguration _configuration;

        public HomeController(AppDbContext context, LimitService limits, IConfiguration configuration)
        {
            _context = context;
            _limits = limits;
            _configuration = configuration;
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
            ViewBag.TodayLeads = leads.Count(x => x.CreatedAt >= today);

            if (!isSuperAdmin && tenantId.HasValue)
            {
                ViewBag.Plan = _limits.GetPlan(tenantId);
                ViewBag.Usage = _limits.GetUsage(tenantId.Value);
                ViewBag.EndsAt = _context.TenantSubscriptions
                    .Where(x => x.TenantId == tenantId && x.IsActive)
                    .Max(x => x.EndsAt);
            }

            return View();
        }

        public IActionResult Privacy()
        {
            ViewBag.SupportEmail = _configuration["Site:DestekEposta"];
            return View();
        }

        [IgnoreAntiforgeryToken]
        public IActionResult Error(int? code)
        {
            ViewBag.Code = code;
            return View();
        }
    }
}
