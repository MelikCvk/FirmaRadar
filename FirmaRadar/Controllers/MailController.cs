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
        private readonly EmailService _emailService;
        private readonly LimitService _limits;
        private readonly UnsubscribeLinks _links;
        private readonly ILogger<MailController> _logger;

        public MailController(AppDbContext context, EmailService emailService, LimitService limits, UnsubscribeLinks links, ILogger<MailController> logger)
        {
            _context = context;
            _emailService = emailService;
            _limits = limits;
            _links = links;
            _logger = logger;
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

        public IActionResult Index()
        {
            var leads = GetAuthorizedLeads().Where(x => !string.IsNullOrEmpty(x.Email));

            ViewBag.Leads = leads.AsNoTracking()
                .Where(x => x.UnsubscribedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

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

            if (lead == null || string.IsNullOrEmpty(lead.Email))
                return Fail("Firma bulunamadı veya e-posta adresi yok.");

            if (lead.UnsubscribedAt != null)
                return Fail("Bu firma ileti almak istemiyor (listeden çıktı).");

            var mailSetting = await _context.TenantMailSettings.FirstOrDefaultAsync(x => x.TenantId == tenantId);

            if (mailSetting == null || string.IsNullOrWhiteSpace(mailSetting.SmtpHost) || string.IsNullOrEmpty(mailSetting.MailPassword))
                return Fail("Mail ayarları eksik. Önce Ayarlar → Mail Ayarları ekranından SMTP bilgilerini girin.");

            subject = ReplaceVariables(subject, lead);
            body = ReplaceVariables(body, lead);

            MimeKit.MimeMessage message;
            try { message = EmailService.BuildMessage(mailSetting, lead.Email, subject, body, _links.Create(Request, lead.Id)); }
            catch (MimeKit.ParseException) { return Fail("Firmanın e-posta adresi geçersiz: " + lead.Email); }

            if (!await _limits.TryConsumeAsync(tenantId, UsageKind.Mail))
                return Fail("Bu ayki mail hakkınız doldu.");

            string? error = null;
            try
            {
                await _emailService.SendAsync(mailSetting, message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Mail gönderilemedi (müşteri {TenantId})", tenantId);
                error = ex is MailKit.Security.AuthenticationException ? "Mail adresi veya şifresi kabul edilmedi." : ex.Message;
            }

            _context.EmailLogs.Add(new EmailLog { LeadId = lead.Id, Email = lead.Email, Subject = subject, IsSuccess = error == null });

            if (error == null)
            {
                if (templateId.HasValue)
                {
                    var template = await GetAuthorizedTemplates().FirstOrDefaultAsync(x => x.Id == templateId.Value);
                    if (template != null)
                        template.UsageCount++;
                }

                LeadStatuses.MarkContacted(lead, "Mail Atıldı");
                TempData["Success"] = "Mail başarıyla gönderildi.";
            }
            else
            {
                await _limits.RefundAsync(tenantId, UsageKind.Mail);
                TempData["Error"] = "Mail gönderilemedi: " + Text.Cut(error, 300);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        private static string ReplaceVariables(string text, Lead lead) => text
            .Replace("{FirmaAdi}", lead.CompanyName)
            .Replace("{Telefon}", lead.Phone ?? "")
            .Replace("{Email}", lead.Email ?? "")
            .Replace("{Adres}", lead.Address ?? "")
            .Replace("{Il}", lead.City ?? "")
            .Replace("{Ilce}", lead.District ?? "");
    }
}
