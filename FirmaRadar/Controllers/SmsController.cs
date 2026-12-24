using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class SmsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly MessageSender _sender;

        public SmsController(AppDbContext context, MessageSender sender)
        {
            _context = context;
            _sender = sender;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<Lead> GetAuthorizedLeads()
        {
            var leads = _context.Leads.AsQueryable();

            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                leads = leads.Where(x => x.TenantId == tenantId);
            }

            return leads;
        }

        public IActionResult Index(int? firma = null)
        {
            // Sabit hatlar SMS alamaz; yalnızca cep numaraları listelenir
            var leads = GetAuthorizedLeads().AsNoTracking()
                .Where(x => !string.IsNullOrEmpty(x.Phone) && x.UnsubscribedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            var mobile = leads.Where(x => Phone.ToMobile(x.Phone) != null).ToList();

            ViewBag.Leads = mobile;
            ViewBag.LandlineCount = leads.Count - mobile.Count;
            ViewBag.Firma = firma;
            ViewBag.Statuses = LeadStatuses.All;
            var tenantId = CurrentTenantId();
            ViewBag.Templates = _context.SmsTemplates.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.TemplateName).ToList();

            var logs = _context.SmsLogs.AsNoTracking()
                .Where(x => GetAuthorizedLeads().Any(l => l.Id == x.LeadId))
                .OrderByDescending(x => x.SentAt)
                .Take(200)
                .ToList();

            return View(logs);
        }

        private IActionResult Fail(string message)
        {
            TempData["Error"] = message;
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> Send(int leadId, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return Fail("SMS mesajı boş olamaz.");

            var lead = await GetAuthorizedLeads().FirstOrDefaultAsync(x => x.Id == leadId);

            if (lead == null)
                return Fail("Firma bulunamadı.");

            if (await _sender.SmsSettingAsync(CurrentTenantId()) is not { } setting)
                return Fail(MessageSender.NoSmsSetting);

            if (await _sender.SmsAsync(CurrentTenantId(), setting, lead, message.Trim()) is { } error)
                return Fail("SMS gönderilemedi: " + error);

            TempData["Success"] = "SMS başarıyla gönderildi.";
            return RedirectToAction("Index");
        }
    }
}
