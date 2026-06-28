using FirmaRadar.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;

        public HomeController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            var isSuperAdmin = HttpContext.Session.GetString("Role") == "SuperAdmin";
            var tenantId = HttpContext.Session.GetInt32("TenantId");

            var leads = _context.Leads.AsNoTracking().AsQueryable();

            if (!isSuperAdmin && tenantId.HasValue)
                leads = leads.Where(x => x.TenantId == tenantId.Value);

            ViewBag.TotalLeads   = leads.Count();
            ViewBag.NewLeads     = leads.Count(x => x.Status == "Yeni");
            ViewBag.MailSent     = leads.Count(x => x.Status == "Mail Atıldı");
            ViewBag.SmsSent      = leads.Count(x => x.Status == "SMS Gönderildi");
            ViewBag.Customers    = leads.Count(x => x.Status == "Müşteri Oldu");
            ViewBag.TodayLeads   = leads.Count(x => x.CreatedAt.Date == DateTime.Today);
            ViewBag.IsSuperAdmin = isSuperAdmin;

            return View();
        }

        public IActionResult Error() => View();
    }
}
