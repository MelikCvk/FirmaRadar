using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class MailSettingsController : Controller
    {
        private readonly AppDbContext _context;

        public MailSettingsController(AppDbContext context)
        {
            _context = context;
        }

        private int? CurrentTenantId()
        {
            return HttpContext.Session.GetInt32("TenantId");
        }

        [HttpGet]
        public IActionResult Index()
        {
            var tenantId = CurrentTenantId();

            if (tenantId == null)
            {
                TempData["Error"] = "Mail ayarları sadece müşteri hesapları için kullanılabilir.";
                return RedirectToAction("Index", "Home");
            }

            var setting = _context.TenantMailSettings
                .FirstOrDefault(x => x.TenantId == tenantId);

            if (setting == null)
            {
                setting = new TenantMailSetting
                {
                    TenantId = tenantId.Value,
                    SmtpHost = "smtp.gmail.com",
                    SmtpPort = 587
                };
            }

            return View(setting);
        }

        [HttpPost]
        public IActionResult Index(TenantMailSetting model)
        {
            var tenantId = CurrentTenantId();

            if (tenantId == null)
            {
                TempData["Error"] = "Müşteri hesabı bulunamadı.";
                return RedirectToAction("Index", "Home");
            }

            var setting = _context.TenantMailSettings
                .FirstOrDefault(x => x.TenantId == tenantId);

            if (setting == null)
            {
                setting = new TenantMailSetting
                {
                    TenantId = tenantId.Value
                };

                _context.TenantMailSettings.Add(setting);
            }

            if (!EmailService.AllowedPorts.Contains(model.SmtpPort))
            {
                TempData["Error"] = "SMTP portu 587, 465, 2525 veya 25 olmalı.";
                return RedirectToAction("Index");
            }

            setting.SmtpHost = (model.SmtpHost ?? string.Empty).Trim();
            setting.SmtpPort = model.SmtpPort;
            setting.MailAddress = (model.MailAddress ?? string.Empty).Trim();

            // Boş bırakılan şifre kayıtlı olanı silmez
            if (!string.IsNullOrEmpty(model.MailPassword))
                setting.MailPassword = model.MailPassword;

            setting.SenderName = (model.SenderName ?? string.Empty).Trim();

            _context.SaveChanges();

            TempData["Success"] = "Mail ayarları kaydedildi.";
            return RedirectToAction("Index");
        }
    }
}