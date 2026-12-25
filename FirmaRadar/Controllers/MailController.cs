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

        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<Lead> GetAuthorizedLeads()
        {
            // Yönetici yalnızca kendi eklediği firmalara yazar; müşterilerin listelerine asla
            var tenantId = CurrentTenantId();
            return _context.Leads.Where(x => x.TenantId == tenantId);
        }

        private IQueryable<MailTemplate> GetAuthorizedTemplates()
        {
            var tenantId = CurrentTenantId();
            var templates = _context.MailTemplates.Where(x => x.IsActive);

            return templates.Where(x =>
                (x.IsSystemTemplate && !_context.TenantMailTemplatePreferences.Any(p => p.TenantId == tenantId && p.MailTemplateId == x.Id && p.IsHidden)) ||
                x.TenantId == tenantId);
        }

        public IActionResult Index(int? firma = null, int? sablon = null)
        {
            var leads = GetAuthorizedLeads().Where(x => !string.IsNullOrEmpty(x.Email));

            ViewBag.Leads = leads.AsNoTracking()
                .Where(x => x.UnsubscribedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            ViewBag.Firma = firma;
            ViewBag.Sablon = sablon;
            ViewBag.Statuses = LeadStatuses.All;
            ViewBag.Templates = GetAuthorizedTemplates().AsNoTracking()
                .OrderBy(x => x.IsSystemTemplate) // kendi şablonları önce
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
