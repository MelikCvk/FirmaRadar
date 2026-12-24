using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class MailTemplatesController : Controller
    {
        private readonly AppDbContext _context;

        public MailTemplatesController(AppDbContext context)
        {
            _context = context;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<MailTemplate> GetAuthorizedTemplates()
        {
            var tenantId = CurrentTenantId();
            var templates = _context.MailTemplates.AsNoTracking().AsQueryable();

            if (!IsSuperAdmin())
            {
                templates = templates.Where(x =>
                    x.IsSystemTemplate ||
                    x.TenantId == tenantId);
            }

            return templates;
        }

        public IActionResult Index()
        {
            var tenantId = CurrentTenantId();

            var templates = GetAuthorizedTemplates()
                .OrderByDescending(x => x.IsSystemTemplate)
                .ThenByDescending(x => x.CreatedAt)
                .ToList();

            var hiddenTemplateIds = new List<int>();

            if (!IsSuperAdmin() && tenantId.HasValue)
            {
                hiddenTemplateIds = _context.TenantMailTemplatePreferences
                    .AsNoTracking()
                    .Where(x => x.TenantId == tenantId.Value && x.IsHidden)
                    .Select(x => x.MailTemplateId)
                    .ToList();
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            ViewBag.TestTo = TempData["DenemeAdres"] as string ?? _context.AppUsers.Where(x => x.Id == userId).Select(x => x.Email).FirstOrDefault();
            if (IsSuperAdmin()) ViewBag.Tenants = _context.Tenants.AsNoTracking().OrderBy(x => x.CompanyName).ToList();
            ViewBag.HiddenTemplateIds = hiddenTemplateIds;
            return View(templates);
        }

        [HttpGet]
        public IActionResult Create() => View(new MailTemplate());

        [HttpPost]
        public IActionResult Create(MailTemplate template)
        {
            if (MailDesign.Validate(template) is { } problem) ModelState.AddModelError("", problem);
            if (!ModelState.IsValid) return View(template);

            template.CreatedAt = DateTime.Now;
            template.UpdatedAt = null;
            template.UsageCount = 0;
            template.IsActive = true;

            if (IsSuperAdmin())
                template.TenantId = null;
            else
            {
                template.TenantId = CurrentTenantId();
                template.IsSystemTemplate = false;
            }

            _context.MailTemplates.Add(template);
            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu kaydedildi.";
            return RedirectToAction("Index");
        }

        /// <summary>Mail ekranında yazılan metni şablon olarak saklar.</summary>
        [HttpPost]
        public IActionResult CreateFromMail(MailTemplate template)
        {
            template.IsSystemTemplate = IsSuperAdmin();
            if (ModelState.IsValid) Create(template);
            else TempData["Error"] = "Şablon adı, konu ve mesaj zorunludur.";
            return RedirectToAction("Index", "Mail");
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var template = GetAuthorizedTemplates().FirstOrDefault(x => x.Id == id);
            if (template == null) return NotFound();

            if (template.IsSystemTemplate && !IsSuperAdmin())
            {
                TempData["Error"] = "Sistem şablonları sadece SuperAdmin tarafından düzenlenebilir.";
                return RedirectToAction("Index");
            }

            return View(template);
        }

        [HttpPost]
        public IActionResult Edit(MailTemplate template)
        {
            var existing = _context.MailTemplates
                .FirstOrDefault(x => x.Id == template.Id);

            if (existing == null) return NotFound();

            // Yetki kontrolü
            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                if (existing.IsSystemTemplate || (existing.TenantId != tenantId))
                {
                    TempData["Error"] = "Bu şablonu düzenleme yetkiniz yok.";
                    return RedirectToAction("Index");
                }
            }

            if (MailDesign.Validate(template) is { } problem) ModelState.AddModelError("", problem);
            if (!ModelState.IsValid) return View(template);

            existing.IsDesigned = template.IsDesigned;
            existing.BrandName = template.BrandName;
            existing.Heading = template.Heading;
            existing.Color = template.Color;
            existing.LogoUrl = template.LogoUrl;
            existing.ImageUrl = template.ImageUrl;
            existing.ButtonText = template.ButtonText;
            existing.ButtonUrl = template.ButtonUrl;
            existing.TemplateName = template.TemplateName;
            existing.Subject = template.Subject;
            existing.Body = template.Body;
            existing.IsActive = template.IsActive;
            existing.UpdatedAt = DateTime.Now;

            if (IsSuperAdmin())
                existing.IsSystemTemplate = template.IsSystemTemplate;

            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var template = _context.MailTemplates.FirstOrDefault(x => x.Id == id);
            if (template == null) return NotFound();

            if (template.IsSystemTemplate)
            {
                TempData["Error"] = "Sistem şablonları silinemez.";
                return RedirectToAction("Index");
            }

            // Yetki: sadece kendi tenant şablonunu silebilir
            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                if (template.TenantId != tenantId)
                {
                    TempData["Error"] = "Bu şablonu silme yetkiniz yok.";
                    return RedirectToAction("Index");
                }
            }

            _context.MailTemplates.Remove(template);
            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu silindi.";
            return RedirectToAction("Index");
        }

        private static readonly Lead Sample = new() { CompanyName = "Örnek Firma", Phone = "0216 000 00 00", Email = "info@ornek.com", City = "İstanbul", District = "Kadıköy", Address = "Örnek Mah." };

        /// <summary>Yazılmakta olan şablonun önizlemesi. templateId verilirse tasarım kayıtlı şablondan, metin formdan gelir (Mail ekranı).</summary>
        [HttpPost]
        public IActionResult Preview(MailTemplate template, int? templateId, [FromServices] UnsubscribeLinks links, [FromServices] SiteSettings settings)
        {
            ModelState.Clear();
            var body = MessageSender.Fill(MailDesign.FillWhatsApp(template.Body ?? "", CurrentTenantId() == null ? settings.WhatsAppAdresi : null), Sample);
            if (templateId != null) template = GetAuthorizedTemplates().FirstOrDefault(x => x.Id == templateId) ?? template;

            var html = template.IsDesigned
                ? MailDesign.Render(template, MessageSender.Fill(template.Heading ?? "", Sample), body, "Gönderen adınız", links.SiteUrl(Request))
                : "<div style=\"padding:24px;background:#fff;font:16px/1.6 system-ui,sans-serif\">" + MailDesign.Plain(body) + "</div>";
            return Content(MailDesign.Page(html, "<p style=\"font-size:12px;color:#6b7480\">Bu e-postayı … gönderdi. Bir daha almak istemiyorsanız listeden çıkabilirsiniz.</p>"), "text/html; charset=utf-8");
        }

        /// <summary>Şablonun örneğini, mail ayarındaki hesaptan seçilen adrese gönderir.</summary>
        [HttpPost]
        public async Task<IActionResult> Test(int id, string? to, [FromServices] MessageSender sender, [FromServices] EmailService email, [FromServices] UnsubscribeLinks links, [FromServices] AttemptLimiter limiter, [FromServices] SiteSettings settings)
        {
            var template = GetAuthorizedTemplates().FirstOrDefault(x => x.Id == id);
            var tenantId = CurrentTenantId();
            var key = $"deneme-mail:{tenantId}";

            if (template == null) TempData["Error"] = "Şablon bulunamadı.";
            else if (await sender.MailSettingAsync(tenantId) is not { } setting) TempData["Error"] = MessageSender.NoMailSetting;
            else if (limiter.IsBlocked(key, 20)) TempData["Error"] = "Bir saat içinde en çok 20 deneme gönderebilirsiniz.";
            else if (await sender.TestRecipientAsync(HttpContext.Session.GetInt32("UserId"), tenantId, to) is not { } recipient) TempData["Error"] = "Deneme için geçerli bir e-posta adresi yazın.";
            else
            {
                TempData["DenemeAdres"] = recipient;
                limiter.Hit(key, TimeSpan.FromHours(1));
                var site = links.SiteUrl(Request);
                try
                {
                    await email.SendAsync(setting, EmailService.BuildMessage(setting, recipient, "[Deneme] " + MessageSender.Fill(template.Subject, Sample),
                        MessageSender.Fill(MailDesign.FillWhatsApp(template.Body, tenantId == null ? settings.WhatsAppAdresi : null), Sample), site, template, MessageSender.Fill(template.Heading ?? "", Sample), site));
                    TempData["Success"] = $"{template.TemplateName}: {setting.MailAddress} adresinden {recipient} adresine gönderildi. Görünmüyorsa spam klasörüne bakın.";
                }
                catch (Exception ex) { TempData["Error"] = "Deneme maili gönderilemedi: " + EmailService.Explain(ex); }
            }

            return RedirectToAction("Index");
        }

        /// <summary>Şablonun düzenlenebilir kopyası. Yönetici seçtiği müşteri hesabına, müşteri kendine kopyalar. id yoksa bütün ürün tasarımları.</summary>
        [HttpPost]
        public async Task<IActionResult> Copy(int? id, int? tenantId)
        {
            var target = IsSuperAdmin() ? tenantId : CurrentTenantId();
            var source = id != null ? GetAuthorizedTemplates().Where(x => x.Id == id)
                : IsSuperAdmin() ? GetAuthorizedTemplates().Where(x => x.TenantId == null && !x.IsSystemTemplate) : null;

            if (target == null || source == null || !await _context.Tenants.AnyAsync(x => x.Id == target))
            {
                TempData["Error"] = "Hesap seçin.";
                return RedirectToAction("Index");
            }

            var names = await _context.MailTemplates.Where(x => x.TenantId == target).Select(x => x.TemplateName).ToListAsync();
            var count = 0;
            foreach (var x in (await source.ToListAsync()).Where(x => id != null || !names.Contains(x.TemplateName)))
            {
                x.Id = 0;
                x.TenantId = target;
                x.IsSystemTemplate = false;
                x.IsActive = true;
                x.UsageCount = 0;
                x.CreatedAt = DateTime.Now;
                x.UpdatedAt = null;
                if (names.Contains(x.TemplateName)) x.TemplateName = Helpers.Text.Cut(x.TemplateName, 190) + " (kopya)";
                _context.MailTemplates.Add(x);
                count++;
            }

            await _context.SaveChangesAsync();
            TempData[count > 0 ? "Success" : "Error"] = count > 0 ? $"{count} şablon kopyalandı." : "Bu şablonlar o hesapta zaten var.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult HideSystemTemplate(int id)
        {
            var tenantId = CurrentTenantId();
            if (tenantId == null)
            {
                TempData["Error"] = "Bu işlem sadece firma hesabı için kullanılabilir.";
                return RedirectToAction("Index");
            }

            var template = _context.MailTemplates.FirstOrDefault(x => x.Id == id && x.IsSystemTemplate);
            if (template == null) return NotFound();

            var preference = _context.TenantMailTemplatePreferences
                .FirstOrDefault(x => x.TenantId == tenantId.Value && x.MailTemplateId == id);

            if (preference == null)
            {
                _context.TenantMailTemplatePreferences.Add(new TenantMailTemplatePreference
                {
                    TenantId = tenantId.Value,
                    MailTemplateId = id,
                    IsHidden = true,
                    CreatedAt = DateTime.Now
                });
            }
            else
            {
                preference.IsHidden = true;
            }

            _context.SaveChanges();
            TempData["Success"] = "Sistem şablonu bu firma için gizlendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult ShowSystemTemplate(int id)
        {
            var tenantId = CurrentTenantId();
            if (tenantId == null)
            {
                TempData["Error"] = "Bu işlem sadece firma hesabı için kullanılabilir.";
                return RedirectToAction("Index");
            }

            var preference = _context.TenantMailTemplatePreferences
                .FirstOrDefault(x => x.TenantId == tenantId.Value && x.MailTemplateId == id);

            if (preference != null)
            {
                preference.IsHidden = false;
                _context.SaveChanges();
            }

            TempData["Success"] = "Sistem şablonu tekrar aktif edildi.";
            return RedirectToAction("Index");
        }
    }
}
