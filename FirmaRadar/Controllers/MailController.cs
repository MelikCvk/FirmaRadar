using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class MailController : Controller
    {
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;

        public MailController(AppDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        private bool IsSuperAdmin()
        {
            return HttpContext.Session.GetString("Role") == "SuperAdmin";
        }

        private int? CurrentTenantId()
        {
            return HttpContext.Session.GetInt32("TenantId");
        }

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

            var templates = _context.MailTemplates
                .Where(x => x.IsActive)
                .AsQueryable();

            if (!IsSuperAdmin())
            {
                var hiddenSystemTemplateIds = _context.TenantMailTemplatePreferences
                    .Where(x => x.TenantId == tenantId && x.IsHidden)
                    .Select(x => x.MailTemplateId)
                    .ToList();

                templates = templates.Where(x =>
                    (x.IsSystemTemplate && !hiddenSystemTemplateIds.Contains(x.Id)) ||
                    x.TenantId == tenantId);
            }

            return templates;
        }

        public IActionResult Index()
        {
            var leads = GetAuthorizedLeads()
                .Where(x => !string.IsNullOrEmpty(x.Email))
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            ViewBag.Leads = leads;

            ViewBag.Templates = GetAuthorizedTemplates()
                .OrderByDescending(x => x.IsSystemTemplate)
                .ThenByDescending(x => x.CreatedAt)
                .ToList();

            var leadIds = leads.Select(x => x.Id).ToList();

            var logs = _context.EmailLogs
                .Where(x => leadIds.Contains(x.LeadId))
                .OrderByDescending(x => x.SentAt)
                .ToList();

            return View(logs);
        }

        [HttpPost]
        public async Task<IActionResult> Send(int leadId, int? templateId, string subject, string body)
        {
            var tenantId = CurrentTenantId();

            if (tenantId == null && !IsSuperAdmin())
            {
                TempData["Error"] = "Müşteri hesabı bulunamadı.";
                return RedirectToAction("Index");
            }

            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == leadId);

            if (lead == null || string.IsNullOrEmpty(lead.Email))
            {
                TempData["Error"] = "Firma bulunamadı veya e-posta adresi yok.";
                return RedirectToAction("Index");
            }

            var mailSetting = _context.TenantMailSettings
                .FirstOrDefault(x => x.TenantId == tenantId);

            if (mailSetting == null)
            {
                TempData["Error"] = "Mail ayarları bulunamadı. Önce Mail Ayarları ekranından SMTP bilgilerini girin.";
                return RedirectToAction("Index");
            }

            subject = ReplaceVariables(subject, lead);
            body = ReplaceVariables(body, lead);

            try
            {
                await _emailService.SendAsync(mailSetting, lead.Email, subject, body);

                _context.EmailLogs.Add(new EmailLog
                {
                    LeadId = lead.Id,
                    Email = lead.Email,
                    Subject = subject,
                    IsSuccess = true,
                    SentAt = DateTime.Now
                });

                if (templateId.HasValue)
                {
                    var template = GetAuthorizedTemplates()
                        .FirstOrDefault(x => x.Id == templateId.Value);

                    if (template != null)
                    {
                        template.UsageCount++;
                        template.UpdatedAt = DateTime.Now;
                    }
                }

                lead.Status = "Mail Atıldı";
                lead.UpdatedAt = DateTime.Now;

                _context.SaveChanges();

                TempData["Success"] = "Mail başarıyla gönderildi.";
            }
            catch (Exception ex)
            {
                _context.EmailLogs.Add(new EmailLog
                {
                    LeadId = lead.Id,
                    Email = lead.Email,
                    Subject = subject,
                    IsSuccess = false,
                    SentAt = DateTime.Now
                });

                _context.SaveChanges();

                TempData["Error"] = "Mail gönderilemedi: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        private string ReplaceVariables(string text, Lead lead)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text
                .Replace("{FirmaAdi}", lead.CompanyName ?? "")
                .Replace("{Telefon}", lead.Phone ?? "")
                .Replace("{Email}", lead.Email ?? "")
                .Replace("{Adres}", lead.Address ?? "")
                .Replace("{Il}", lead.City ?? "")
                .Replace("{Ilce}", lead.District ?? "");
        }
    }
}