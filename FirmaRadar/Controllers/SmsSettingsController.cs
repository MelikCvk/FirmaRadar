using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SmsSettingsController : Controller
    {
        private readonly AppDbContext _context;

        public SmsSettingsController(AppDbContext context)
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
                TempData["Error"] = "SMS ayarları sadece müşteri hesapları için kullanılabilir.";
                return RedirectToAction("Index", "Home");
            }

            var setting = _context.TenantSmsSettings
                .FirstOrDefault(x => x.TenantId == tenantId);

            if (setting == null)
            {
                setting = new TenantSmsSetting
                {
                    TenantId = tenantId.Value,
                    ProviderName = "Netgsm",
                    IsActive = true
                };
            }

            return View(setting);
        }

        [HttpPost]
        public IActionResult Index(TenantSmsSetting model)
        {
            var tenantId = CurrentTenantId();

            if (tenantId == null)
            {
                TempData["Error"] = "Müşteri hesabı bulunamadı.";
                return RedirectToAction("Index", "Home");
            }

            var setting = _context.TenantSmsSettings
                .FirstOrDefault(x => x.TenantId == tenantId);

            if (setting == null)
            {
                setting = new TenantSmsSetting
                {
                    TenantId = tenantId.Value
                };

                _context.TenantSmsSettings.Add(setting);
            }

            setting.ProviderName = model.ProviderName;
            setting.Username = model.Username ?? string.Empty;
            setting.Password = model.Password ?? string.Empty;
            setting.ApiKey = model.ApiKey;
            setting.ApiSecret = model.ApiSecret;
            setting.CustomerCode = model.CustomerCode;
            setting.Header = model.Header ?? string.Empty;
            setting.IsActive = model.IsActive;

            _context.SaveChanges();

            TempData["Success"] = "SMS ayarları kaydedildi.";
            return RedirectToAction("Index");
        }
    }
}