using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    /// <summary>Gönderim yapılacak mail hesabı. Müşteride kendi kaydına, yöneticide sistem maili ayarına yazılır.</summary>
    public class MailSettingsController(AppDbContext db, SiteSettings settings, EmailService email, MessageSender sender, AttemptLimiter limiter) : Controller
    {
        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        [HttpGet]
        public async Task<IActionResult> Index() => View(TenantId is { } id
            ? await db.TenantMailSettings.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == id) ?? new TenantMailSetting { SmtpPort = 465 }
            : settings.MailForm);

        [HttpPost]
        public async Task<IActionResult> Index(TenantMailSetting model, string? dene, string? to)
        {
            var tenantId = TenantId;
            var host = (model.SmtpHost ?? "").Trim();
            var address = (model.MailAddress ?? "").Trim();
            var name = (model.SenderName ?? "").Trim();

            var problem = !EmailService.AllowedPorts.Contains(model.SmtpPort) ? "SMTP portu 587, 465, 2525 veya 25 olmalı."
                : host.Length > 150 || address.Length > 150 || name.Length > 150 ? "Alanlar en fazla 150 karakter olabilir." : null;
            if (problem != null)
            {
                TempData["Error"] = problem;
                return RedirectToAction("Index");
            }

            if (tenantId is { } id)
            {
                var setting = await db.TenantMailSettings.FirstOrDefaultAsync(x => x.TenantId == id);
                if (setting == null) db.TenantMailSettings.Add(setting = new TenantMailSetting { TenantId = id });

                setting.SmtpHost = host;
                setting.SmtpPort = model.SmtpPort;
                setting.MailAddress = address;
                setting.SenderName = name;
                // Boş bırakılan şifre kayıtlı olanı silmez
                if (!string.IsNullOrEmpty(model.MailPassword)) setting.MailPassword = model.MailPassword;
                await db.SaveChangesAsync();
            }
            else
                await settings.SaveMailAsync(db, host, model.SmtpPort, address, model.MailPassword ?? "", name);

            TempData["Success"] = "Mail ayarları kaydedildi.";
            if (dene != null) await TestAsync(tenantId, to);
            return RedirectToAction("Index");
        }

        private async Task TestAsync(int? tenantId, string? to)
        {
            var key = $"deneme-mail:{tenantId}";
            string? error;

            if (await sender.MailSettingAsync(tenantId) is not { } mail) error = "Sunucu, adres ve şifre dolu olmalı.";
            else if (limiter.IsBlocked(key, 20)) error = "Bir saat içinde en çok 20 deneme gönderebilirsiniz.";
            else if (await sender.TestRecipientAsync(HttpContext.Session.GetInt32("UserId"), tenantId, to) is not { } recipient) error = "Geçerli bir e-posta adresi yazın.";
            else
            {
                limiter.Hit(key, TimeSpan.FromHours(1));
                try
                {
                    var answer = await email.SendAsync(mail, EmailService.BuildSystemMessage(mail, recipient, "Deneme maili", "Mail ayarlarınız çalışıyor. Firmalara gönderime başlayabilirsiniz."));
                    TempData["Success"] = $"Kaydedildi. Deneme maili {mail.MailAddress} adresinden {recipient} adresine gönderildi. Sunucunun yanıtı: {answer}";
                    return;
                }
                catch (Exception ex) { error = EmailService.Explain(ex); }
            }

            TempData["Error"] = "Deneme maili gönderilemedi: " + error;
        }
    }
}
