using FirmaRadar.Data;
using FirmaRadar.Models;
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

            setting.SmtpHost = model.SmtpHost;
            setting.SmtpPort = model.SmtpPort;
            setting.MailAddress = model.MailAddress;
            setting.MailPassword = model.MailPassword;
            setting.SenderName = model.SenderName;

            _context.SaveChanges();

            TempData["Success"] = "Mail ayarları kaydedildi.";
            return RedirectToAction("Index");
        }
    }
}