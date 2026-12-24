using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class LeadsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LimitService _limitService;

        public LeadsController(AppDbContext context, LimitService limitService)
        {
            _context = context;
            _limitService = limitService;
        }

        private bool IsSuperAdmin()
        {
            return HttpContext.Session.GetString("Role") == "SuperAdmin";
        }

        private int? CurrentTenantId()
        {
            return HttpContext.Session.GetInt32("TenantId");
        }

        private IQueryable<Lead> GetAuthorizedLeads(bool asNoTracking = true)
        {
            IQueryable<Lead> leads = _context.Leads;

            if (asNoTracking)
                leads = leads.AsNoTracking();

            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                leads = leads.Where(x => x.TenantId == tenantId);
            }

            return leads;
        }

        public const int PageSize = 100;

        public IActionResult Index(string? search, string? status, int page = 1)
        {
            ViewBag.Statuses = LeadStatuses.All;

            var leads = GetAuthorizedLeads();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                leads = leads.Where(x =>
                    x.CompanyName.Contains(search) ||
                    (x.Phone != null && x.Phone.Contains(search)) ||
                    (x.Email != null && x.Email.Contains(search)) ||
                    (x.City != null && x.City.Contains(search)) ||
                    (x.District != null && x.District.Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(status))
                leads = leads.Where(x => x.Status == status);

            ViewBag.Search = search;
            ViewBag.Status = status;

            var total = leads.Count();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Clamp(page, 1, pages);

            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.Pages = pages;

            return View(leads.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
                .Skip((page - 1) * PageSize).Take(PageSize).ToList());
        }

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Statuses = LeadStatuses.All;

            return View(new Lead
            {
                Status = "Yeni"
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Lead lead)
        {
            ViewBag.Statuses = LeadStatuses.All;

            if (!ModelState.IsValid)
                return View(lead);

            if (!_limitService.CanAddLead(CurrentTenantId(), HttpContext.Session.GetString("Role")))
            {
                TempData["Error"] = _limitService.GetLeadLimitMessage(CurrentTenantId());
                return RedirectToAction("Index");
            }

            lead.Id = 0;
            lead.Tenant = null;
            lead.CreatedAt = DateTime.Now;
            lead.UpdatedAt = null;
            lead.Status = string.IsNullOrWhiteSpace(lead.Status) ? "Yeni" : lead.Status;

            if (!IsSuperAdmin())
                lead.TenantId = CurrentTenantId();

            _context.Leads.Add(lead);
            _context.SaveChanges();

            TempData["Success"] = "Firma başarıyla eklendi.";
            return RedirectToAction("Index");
        }

        public IActionResult Details(int id)
        {
            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            return View(lead);
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            ViewBag.Statuses = LeadStatuses.All;

            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            return View(lead);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Lead lead)
        {
            ViewBag.Statuses = LeadStatuses.All;

            if (!ModelState.IsValid)
                return View(lead);

            var existingLead = GetAuthorizedLeads(asNoTracking: false)
                .FirstOrDefault(x => x.Id == lead.Id);

            if (existingLead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            existingLead.CompanyName = lead.CompanyName;
            existingLead.Phone = lead.Phone;
            existingLead.Email = lead.Email;
            existingLead.Website = lead.Website;
            existingLead.Address = lead.Address;
            existingLead.City = lead.City;
            existingLead.District = lead.District;
            existingLead.Sector = lead.Sector;
            existingLead.Status = string.IsNullOrWhiteSpace(lead.Status) ? "Yeni" : lead.Status;
            existingLead.Notes = lead.Notes;
            existingLead.UpdatedAt = DateTime.Now;

            _context.SaveChanges();

            TempData["Success"] = "Firma güncellendi.";
            return RedirectToAction("Index");
        }

        /// <summary>Firma telefonla ya da yüz yüze "bana yazmayın" derse elle işaretlenir.</summary>
        [HttpPost]
        public IActionResult Unsubscribe(int id)
        {
            var lead = GetAuthorizedLeads(asNoTracking: false).FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            lead.UnsubscribedAt ??= DateTime.Now;
            _context.SaveChanges();

            TempData["Success"] = "Bu firmaya artık mail ve SMS gönderilmeyecek.";
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var existingLead = GetAuthorizedLeads(asNoTracking: false)
                .FirstOrDefault(x => x.Id == id);

            if (existingLead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            _context.Leads.Remove(existingLead);
            _context.SaveChanges();

            TempData["Success"] = "Firma silindi.";
            return RedirectToAction("Index");
        }
    }
}