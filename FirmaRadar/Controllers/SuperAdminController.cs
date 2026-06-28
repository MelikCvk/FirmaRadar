using FirmaRadar.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class SuperAdminController : Controller
    {
        private readonly AppDbContext _context;

        public SuperAdminController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            // Filter zaten SuperAdmin kontrolü yapar; bu kontrol ekstra güvence
            if (HttpContext.Session.GetString("Role") != "SuperAdmin")
                return RedirectToAction("Index", "Home");

            ViewBag.TotalTenants = _context.Tenants.AsNoTracking().Count();
            ViewBag.TotalUsers   = _context.AppUsers.AsNoTracking().Count();
            ViewBag.TotalLeads   = _context.Leads.AsNoTracking().Count();
            ViewBag.TotalSms     = _context.SmsLogs.AsNoTracking().Count();
            ViewBag.TotalEmails  = _context.EmailLogs.AsNoTracking().Count();

            var tenants = _context.Tenants
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            return View(tenants);
        }
    }
}
