using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SmsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly SmsProviderFactory _smsProviderFactory;

        public SmsController(AppDbContext context, SmsProviderFactory smsProviderFactory)
        {
            _context = context;
            _smsProviderFactory = smsProviderFactory;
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

        public IActionResult Index()
        {
            var leads = GetAuthorizedLeads()
                .Where(x => !string.IsNullOrEmpty(x.Phone))
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            ViewBag.Leads = leads;
            ViewBag.Statuses = LeadStatuses.All;

            var leadIds = leads.Select(x => x.Id).ToList();

            var logs = _context.SmsLogs
                .Where(x => x.LeadId.HasValue && leadIds.Contains(x.LeadId.Value))
                .OrderByDescending(x => x.SentAt)
                .ToList();

            return View(logs);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(int leadId, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                TempData["Error"] = "SMS mesajı boş olamaz.";
                return RedirectToAction("Index");
            }

            var tenantId = CurrentTenantId();

            if (tenantId == null && !IsSuperAdmin())
            {
                TempData["Error"] = "Müşteri hesabı bulunamadı.";
                return RedirectToAction("Index");
            }

            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == leadId);

            if (lead == null || string.IsNullOrWhiteSpace(lead.Phone))
            {
                TempData["Error"] = "Firma bulunamadı veya telefon numarası yok.";
                return RedirectToAction("Index");
            }

            var setting = _context.TenantSmsSettings
                .FirstOrDefault(x => x.TenantId == tenantId && x.IsActive);

            if (setting == null)
            {
                TempData["Error"] = "SMS ayarları bulunamadı. Ayarlar bölümünden SMS sağlayıcı bilgilerini girin.";
                return RedirectToAction("Index");
            }

            var provider = _smsProviderFactory.Create(setting.ProviderName);
            var result = await provider.SendAsync(setting, lead.Phone, message.Trim());

            _context.SmsLogs.Add(new SmsLog
            {
                LeadId = lead.Id,
                ToPhone = lead.Phone,
                Message = message.Trim(),
                IsSuccess = result.IsSuccess,
                ErrorMessage = result.IsSuccess ? null : result.RawResponse,
                SentAt = DateTime.Now
            });

            if (result.IsSuccess)
            {
                lead.Status = "SMS Gönderildi";
                lead.UpdatedAt = DateTime.Now;
                TempData["Success"] = "SMS başarıyla gönderildi.";
            }
            else
            {
                TempData["Error"] = "SMS gönderilemedi: " + result.Message;
            }

            _context.SaveChanges();

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendBulk(string targetGroup, string? targetStatus, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                TempData["Error"] = "SMS mesajı boş olamaz.";
                return RedirectToAction("Index");
            }

            var tenantId = CurrentTenantId();

            if (tenantId == null && !IsSuperAdmin())
            {
                TempData["Error"] = "Müşteri hesabı bulunamadı.";
                return RedirectToAction("Index");
            }

            var setting = _context.TenantSmsSettings
                .FirstOrDefault(x => x.TenantId == tenantId && x.IsActive);

            if (setting == null)
            {
                TempData["Error"] = "SMS ayarları bulunamadı. Ayarlar bölümünden SMS sağlayıcı bilgilerini girin.";
                return RedirectToAction("Index");
            }

            var leadsQuery = GetAuthorizedLeads()
                .Where(x => !string.IsNullOrEmpty(x.Phone));

            if (targetGroup == "status" && !string.IsNullOrWhiteSpace(targetStatus))
            {
                leadsQuery = leadsQuery.Where(x => x.Status == targetStatus);
            }
            else if (targetGroup == "new")
            {
                leadsQuery = leadsQuery.Where(x => x.Status == "Yeni");
            }
            else if (targetGroup == "customers")
            {
                leadsQuery = leadsQuery.Where(x => x.Status == "Müşteri Oldu");
            }

            var leads = leadsQuery
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            if (!leads.Any())
            {
                TempData["Error"] = "Seçilen kritere uygun telefon numaralı firma bulunamadı.";
                return RedirectToAction("Index");
            }

            var provider = _smsProviderFactory.Create(setting.ProviderName);

            int successCount = 0;
            int failedCount = 0;

            foreach (var lead in leads)
            {
                var result = await provider.SendAsync(setting, lead.Phone!, message.Trim());

                _context.SmsLogs.Add(new SmsLog
                {
                    LeadId = lead.Id,
                    ToPhone = lead.Phone,
                    Message = message.Trim(),
                    IsSuccess = result.IsSuccess,
                    ErrorMessage = result.IsSuccess ? null : result.RawResponse,
                    SentAt = DateTime.Now
                });

                if (result.IsSuccess)
                {
                    successCount++;
                    lead.Status = "SMS Gönderildi";
                    lead.UpdatedAt = DateTime.Now;
                }
                else
                {
                    failedCount++;
                }

                _context.SaveChanges();
            }

            TempData["Success"] = $"{successCount} SMS başarıyla gönderildi. {failedCount} SMS başarısız oldu.";

            return RedirectToAction("Index");
        }
    }
}