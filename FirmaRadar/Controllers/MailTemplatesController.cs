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
                .Include(x => x.Tenant)
                .OrderBy(x => x.TenantId != null && x.TenantId != tenantId) // yöneticide müşterilerin şablonları en altta
                .ThenBy(x => x.IsSystemTemplate)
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

        /// <summary>Mail ekranında yazılan metni şablon olarak saklar. Seçili şablon tasarımlıysa logosu, rengi, görseli ve düğmesi de gelir.</summary>
        [HttpPost]
        public IActionResult CreateFromMail(MailTemplate template, int? templateId)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Şablon adı, konu ve mesaj zorunludur.";
                return RedirectToAction("Index", "Mail");
            }

            template.IsSystemTemplate = false;
            if (templateId != null && GetAuthorizedTemplates().FirstOrDefault(x => x.Id == templateId && x.IsDesigned) is { } design)
            {
                (template.IsDesigned, template.BrandName, template.Heading, template.Color) = (true, design.BrandName, design.Heading, design.Color);
                (template.LogoUrl, template.ImageUrl, template.ButtonText, template.ButtonUrl) = (design.LogoUrl, design.ImageUrl, design.ButtonText, design.ButtonUrl);
            }

            Create(template);
            if (template.Id == 0) TempData["Error"] = "Şablon kaydedilemedi: " + MailDesign.Validate(template);
            return RedirectToAction("Index", "Mail", template.Id == 0 ? null : new { sablon = template.Id });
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

        /// <summary>Yazılmakta olan şablonun önizlemesi. templateId verilirse tasarım kayıtlı şablondan gelir; metin formda yoksa o da. leadId verilirse o firmanın bilgileriyle dolar.</summary>
        [HttpPost]
        public IActionResult Preview(MailTemplate template, int? templateId, int? leadId, [FromServices] UnsubscribeLinks links, [FromServices] SiteSettings settings)
        {
            ModelState.Clear();
            var tenantId = CurrentTenantId();
            var lead = leadId == null ? Sample : _context.Leads.AsNoTracking().FirstOrDefault(x => x.Id == leadId && x.TenantId == tenantId) ?? Sample;
            var saved = templateId == null ? null : GetAuthorizedTemplates().FirstOrDefault(x => x.Id == templateId);
            var body = MessageSender.Fill(MailDesign.FillWhatsApp((Request.Form.ContainsKey("body") ? template.Body : saved?.Body) ?? "", tenantId == null ? settings.WhatsAppAdresi : null), lead);
            template = saved ?? template;

            var html = template.IsDesigned
                ? MailDesign.Render(template, MessageSender.Fill(template.Heading ?? "", lead), body, "Gönderen adınız", links.SiteUrl(Request))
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
                    var answer = await email.SendAsync(setting, EmailService.BuildMessage(setting, recipient, "[Deneme] " + MessageSender.Fill(template.Subject, Sample),
                        MessageSender.Fill(MailDesign.FillWhatsApp(template.Body, tenantId == null ? settings.WhatsAppAdresi : null), Sample), site, template, MessageSender.Fill(template.Heading ?? "", Sample), site));
                    TempData["Success"] = $"{template.TemplateName}: {setting.MailAddress} adresinden {recipient} adresine gönderildi. Sunucunun yanıtı: {answer}";
                }
                catch (Exception ex) { TempData["Error"] = "Deneme maili gönderilemedi: " + EmailService.Explain(ex); }
            }

            return RedirectToAction("Index");
        }

        /// <summary>
        /// Aynı adrese düz yazıdan tam tasarıma dört mail yollar. Hangisinin ulaşmadığı, maili neyin durdurduğunu gösterir.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> DeliveryTest(string? to, string? bicim, [FromServices] MessageSender sender, [FromServices] EmailService email, [FromServices] UnsubscribeLinks links, [FromServices] AttemptLimiter limiter, [FromServices] SiteSettings settings)
        {
            var tenantId = CurrentTenantId();
            var key = $"iletim-testi:{tenantId}";
            var template = await GetAuthorizedTemplates().Where(x => x.IsDesigned && x.IsActive && (x.TenantId == tenantId || x.IsSystemTemplate))
                .OrderByDescending(x => x.ImageUrl != null).ThenBy(x => x.Id).FirstOrDefaultAsync();

            if (template == null) TempData["Error"] = "Test için tasarımlı bir şablon gerekiyor.";
            else if (await sender.MailSettingAsync(tenantId) is not { } setting) TempData["Error"] = MessageSender.NoMailSetting;
            else if (limiter.IsBlocked(key, 5)) TempData["Error"] = "Bir saat içinde en çok 5 iletim testi yapabilirsiniz.";
            else if (await sender.TestRecipientAsync(HttpContext.Session.GetInt32("UserId"), tenantId, to) is not { } recipient) TempData["Error"] = "Test için geçerli bir e-posta adresi yazın.";
            else
            {
                TempData["DenemeAdres"] = recipient;
                limiter.Hit(key, TimeSpan.FromHours(1));
                var site = links.SiteUrl(Request);
                var body = MessageSender.Fill(MailDesign.FillWhatsApp(template.Body, tenantId == null ? settings.WhatsAppAdresi : null), Sample);
                var heading = MessageSender.Fill(template.Heading ?? "", Sample);
                MimeKit.MimeMessage Mail(int no, string kind, MailTemplate? design) => EmailService.BuildMessage(setting, recipient, $"İletim testi {no}/4: {kind}", body, site, design, heading, site);

                var steps = new List<(string Kind, Func<MimeKit.MimeMessage> Build)>
                {
                    ("kısa düz yazı", () => EmailService.BuildSystemMessage(setting, recipient, "İletim testi 1/4: kısa düz yazı", "Bu mail ulaştıysa hesabınız mail gönderebiliyor.")),
                    ("tasarımsız metin", () => Mail(2, "tasarımsız metin", null)),
                    ("tasarımlı, görselsiz", () => { var (logo, image) = (template.LogoUrl, template.ImageUrl); (template.LogoUrl, template.ImageUrl) = (null, null); var m = Mail(3, "tasarımlı, görselsiz", template); (template.LogoUrl, template.ImageUrl) = (logo, image); return m; }),
                    ("tam tasarım", () => Mail(4, "tam tasarım", template))
                };

                // Sade biçim: her mail bir öncekine tek bir şey ekler; ilk gelmeyen, maili durduran parçayı gösterir.
                // Yalnızca yönetici: metin onun ürününü anlatır, son mail sunucunun kendi servisinden gider.
                var simple = bicim == "sade" && tenantId == null;
                if (simple)
                {
                    const string text = "Merhaba,\n\nKafe ve restoranlara QR menü hazırlıyorum. Fiyat değişince menüyü yeniden bastırmanız gerekmiyor, telefondan güncelliyorsunuz.\n\nİlgilenirseniz bu maili yanıtlayın, size uygun bir saatte kısaca göstereyim.";
                    const string menu = "https://qrmenu.cevikpos.com/ornek-kafe";
                    MimeKit.MimeMessage Simple(int no, string kind, string? url = null, string? leave = null) => EmailService.BuildSimple(setting, recipient, $"Sade deneme {no}: {kind}", text, "Örnek menüyü aç", url, leave);
                    steps =
                    [
                        ("bağlantısız", () => Simple(1, "bağlantısız")),
                        ("düğmeli", () => Simple(2, "düğmeli", menu)),
                        ("düğme ve çıkış bağlantısı", () => Simple(3, "düğme ve çıkış bağlantısı", menu, site)),
                        ("düğmeli, sunucunun kendi mail servisi", () => Simple(4, "düğmeli, sunucunun kendi mail servisi", menu))
                    ];
                }

                var lines = new List<string> { $"{DateTime.Now:dd.MM.yyyy HH:mm} · {setting.MailAddress} adresinden {recipient} adresine" };
                foreach (var (kind, build) in steps)
                {
                    var no = lines.Count;
                    var route = simple && no == 4
                        ? new TenantMailSetting { SmtpHost = "localhost", SmtpPort = 25, MailAddress = setting.MailAddress, MailPassword = setting.MailPassword, SenderName = setting.SenderName }
                        : setting;
                    try { lines.Add($"{no}. {kind}: sunucu kabul etti ({await email.SendAsync(route, build())})"); }
                    catch (Exception ex)
                    {
                        lines.Add($"{no}. {kind}: GÖNDERİLEMEDİ. {EmailService.Explain(ex)}");
                        if (ex is MailKit.Security.AuthenticationException or System.Net.Sockets.SocketException or TimeoutException or MailKit.Security.SslHandshakeException && !simple) break; // diğerleri de aynı yerde takılır
                    }
                }

                TempData["Iletim"] = string.Join("\n", lines);
            }

            return RedirectToAction("Index");
        }

        /// <summary>Gönderen kutusuna düşen "teslim edilemedi" bildirimleri ve nedenleri.</summary>
        [HttpPost]
        public async Task<IActionResult> Bounces([FromServices] MessageSender sender, [FromServices] BounceReader reader, [FromServices] AttemptLimiter limiter)
        {
            var tenantId = CurrentTenantId();
            var key = $"geri-donen:{tenantId}";

            if (await sender.MailSettingAsync(tenantId) is not { } setting) TempData["Error"] = MessageSender.NoMailSetting;
            else if (limiter.IsBlocked(key, 20)) TempData["Error"] = "Çok sık denediniz. Bir saat sonra tekrar bakın.";
            else
            {
                limiter.Hit(key, TimeSpan.FromHours(1));
                try
                {
                    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(40));
                    var bounces = await reader.ReadAsync(setting, limit.Token);
                    // Bildirim TempData çerezine sığsın diye son 5 tanesi
                    TempData["Iletim"] = bounces.Count == 0
                        ? $"Son 7 günde {setting.MailAddress} kutusuna geri dönen mail bildirimi düşmemiş."
                        : $"Son 7 günde geri dönen {bounces.Count} mail:\n" + string.Join("\n", bounces.Take(5).Select(x => $"{x.Date.LocalDateTime:dd.MM HH:mm} · {x.Recipient}: {x.Reason}"));
                }
                catch (Exception ex) { TempData["Error"] = "Gönderen kutusu okunamadı: " + EmailService.Explain(ex); }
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
