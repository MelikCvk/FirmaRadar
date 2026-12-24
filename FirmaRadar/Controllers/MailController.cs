using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class MailController : Controller
    {
        private readonly AppDbContext _context;
        private readonly MessageSender _sender;
        private readonly UnsubscribeLinks _links;

        public MailController(AppDbContext context, MessageSender sender, UnsubscribeLinks links)
        {
            _context = context;
            _sender = sender;
            _links = links;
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

        private IQueryable<MailTemplate> GetAuthorizedTemplates()
        {
            var tenantId = CurrentTenantId();
            var templates = _context.MailTemplates.Where(x => x.IsActive);

            if (!IsSuperAdmin())
            {
                templates = templates.Where(x =>
                    (x.IsSystemTemplate && !_context.TenantMailTemplatePreferences.Any(p => p.TenantId == tenantId && p.MailTemplateId == x.Id && p.IsHidden)) ||
                    x.TenantId == tenantId);
            }

            return templates;
        }

        public IActionResult Index(int? firma = null)
        {
            var leads = GetAuthorizedLeads().Where(x => !string.IsNullOrEmpty(x.Email));

            ViewBag.Leads = leads.AsNoTracking()
                .Where(x => x.UnsubscribedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            ViewBag.Firma = firma;
            ViewBag.Statuses = LeadStatuses.All;
            ViewBag.Templates = GetAuthorizedTemplates().AsNoTracking()
                .OrderByDescending(x => x.IsSystemTemplate)
                .ThenByDescending(x => x.CreatedAt)
                .ToList();

            var logs = _context.EmailLogs.AsNoTracking()
                .Where(x => GetAuthorizedLeads().Any(l => l.Id == x.LeadId))
                .OrderByDescending(x => x.SentAt)
                .Take(200)
                .ToList();

            return View(logs);
        }

        [HttpPost]
        public async Task<IActionResult> Send(int leadId, int? templateId, string subject, string body)
        {
            var tenantId = CurrentTenantId();

            IActionResult Fail(string message)
            {
                TempData["Error"] = message;
                return RedirectToAction("Index");
            }

            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
                return Fail("Konu ve mesaj zorunludur.");

            var lead = await GetAuthorizedLeads().FirstOrDefaultAsync(x => x.Id == leadId);

            if (lead == null)
                return Fail("Firma bulunamadı.");

            if (await _sender.MailSettingAsync(tenantId) is not { } setting)
                return Fail(MessageSender.NoMailSetting);

            if (await _sender.MailAsync(tenantId, setting, lead, subject, body, templateId, _links.SiteUrl(Request)) is { } error)
                return Fail("Mail gönderilemedi: " + error);

            TempData["Success"] = "Mail başarıyla gönderildi.";
            return RedirectToAction("Index");
        }
    }
}
