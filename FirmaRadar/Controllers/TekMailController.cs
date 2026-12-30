using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    /// <summary>
    /// Firmalara tek tek, elle gözden geçirilen düz yazı mail. Toplu gönderim Mail kampanyalarındadır;
    /// burada seçilen firmalara mailler ayrı ayrı ve aralıklı gider (ekran sırayla Send çağırır).
    /// </summary>
    public class TekMailController(AppDbContext db, LimitService limits, MessageSender sender, UnsubscribeLinks links) : Controller
    {
        public const int PageSize = 30, DailyAdvice = 15;

        /// <summary>Seçilenlere sırayla gönderirken iki mail arasındaki bekleme seçenekleri (saniye); ilk açılışta DefaultPause seçilidir.</summary>
        public static readonly int[] Pauses = [20, 45, 60, 120, 300];
        public const int DefaultPause = 45;

        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<Lead> Mine()
        {
            var tenantId = TenantId;
            return db.Leads.Where(x => x.TenantId == tenantId);
        }

        /// <summary>Kullanılabilen tasarımlı şablonlar; hesabın kendi şablonları önce.</summary>
        private IQueryable<MailTemplate> Designs() => Templates().Where(x => x.IsDesigned);

        private IQueryable<MailTemplate> Templates()
        {
            var tenantId = TenantId;
            return db.MailTemplates.AsNoTracking().Where(x => x.IsActive && (x.TenantId == tenantId && !x.IsSystemTemplate ||
                x.IsSystemTemplate && !db.TenantMailTemplatePreferences.Any(p => p.TenantId == tenantId && p.MailTemplateId == x.Id && p.IsHidden)))
                .OrderBy(x => x.IsSystemTemplate).ThenBy(x => x.TemplateName);
        }

        private static string Key(string? email) => (email ?? "").Trim().ToLowerInvariant();

        public async Task<IActionResult> Index(string? sektor = null, int? firma = null, string? firmalar = null, string? tur = null, string? alan = null)
        {
            var tenantId = TenantId;
            var leads = await Mine().AsNoTracking().Where(x => x.Email != null && x.Email != "").OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).ToListAsync();
            var sent = (await db.EmailLogs.AsNoTracking().Where(x => x.IsSuccess && x.Lead!.TenantId == tenantId).Select(x => new { x.LeadId, x.Email, x.SentAt }).ToListAsync());
            var last = sent.GroupBy(x => x.LeadId).ToDictionary(x => x.Key, x => x.Max(y => y.SentAt));

            // Aynı adres birden çok firmada olabilir: birine yazıldıysa ya da biri istemediyse diğeri de sıraya girmez
            var closed = sent.Select(x => Key(x.Email)).Concat(leads.Where(x => x.UnsubscribedAt != null || x.MailSkippedAt != null).Select(x => Key(x.Email))).ToHashSet();
            var queue = leads.Where(x => !closed.Contains(Key(x.Email)) && x.Status is not ("Müşteri Oldu" or "İlgilenmedi")).DistinctBy(x => Key(x.Email)).ToList();

            // Alanlar yalnızca yöneticinin firmalarında hesaplanır
            ViewBag.Admin = HttpContext.Session.GetString("Role") == "SuperAdmin";
            ViewBag.Area = alan;
            ViewBag.Areas = new List<(string Kod, string Ad, int Adet)>();
            if (ViewBag.Admin)
            {
                ViewBag.Areas = FirmaAlani.Hepsi.Select(x => (x.Kod, x.Ad, Adet: queue.Count(y => FirmaAlani.Kod(y) == x.Kod))).Where(x => x.Adet > 0).ToList();
                if (!string.IsNullOrEmpty(alan)) queue = queue.Where(x => FirmaAlani.Kod(x) == alan).ToList();
            }

            ViewBag.Sectors = queue.Where(x => !string.IsNullOrWhiteSpace(x.Sector)).GroupBy(x => x.Sector!).OrderByDescending(x => x.Count()).Select(x => (x.Key, x.Count())).ToList();
            ViewBag.Sector = sektor;
            if (!string.IsNullOrEmpty(sektor)) queue = queue.Where(x => x.Sector == sektor).ToList();

            if (firma != null && leads.FirstOrDefault(x => x.Id == firma && x.UnsubscribedAt == null) is { } first)
                queue = queue.Where(x => x.Id != first.Id).Prepend(first).ToList();

            // Firmalarım'dan ya da panelden seçilenler: yalnızca onlar, daha önce yazılmış olsa da
            var picked = Takip.Secilenler(firmalar);
            if (picked.Count > 0)
                queue = leads.Where(x => picked.Contains(x.Id) && x.UnsubscribedAt == null).DistinctBy(x => Key(x.Email)).ToList();
            ViewBag.Picked = picked.Count;
            ViewBag.Reminder = tur == "hatirlatma";

            ViewBag.Total = queue.Count;
            ViewBag.Today = sent.Count(x => x.SentAt >= DateTime.Today);
            ViewBag.Last = last;
            ViewBag.History = leads.Where(x => last.ContainsKey(x.Id) || x.MailSkippedAt != null)
                .OrderByDescending(x => last.TryGetValue(x.Id, out var at) ? at : x.MailSkippedAt).Take(50).ToList();
            var templates = await Templates().ToListAsync();
            ViewBag.Designs = templates.Where(x => x.IsDesigned).ToList();
            ViewBag.Texts = templates.Where(x => !x.IsDesigned).ToList();
            ViewBag.Sender = (await sender.MailSettingAsync(tenantId))?.MailAddress;
            return View(queue.Take(PageSize).ToList());
        }

        /// <summary>Tek firmaya gönderir. templateId verilirse mail o tasarımla gider. cevap: firma yanıt verdi, bu ikinci mail; durum Görüşüldü olur.</summary>
        [HttpPost]
        public async Task<IActionResult> Send(int id, string? subject, string? body, int? templateId, bool cevap = false)
        {
            if (limits.IsLocked(TenantId, UsageKind.Mail)) return StatusCode(403);
            if (await Mine().FirstOrDefaultAsync(x => x.Id == id) is not { } lead) return NotFound();

            subject = (subject ?? "").ReplaceLineEndings(" ").Trim();
            body = (body ?? "").Trim();
            if (subject.Length is 0 or > 200) return Json(new { hata = "Konu yazın (en fazla 200 karakter)." });
            if (body.Length is 0 or > 3000) return Json(new { hata = "Mesaj yazın (en fazla 3000 karakter)." });
            if (await sender.MailSettingAsync(TenantId) is not { } setting) return Json(new { hata = MessageSender.NoMailSetting });

            if (templateId != null && !await Designs().AnyAsync(x => x.Id == templateId)) return Json(new { hata = "Şablon bulunamadı. Sayfayı yenileyin." });

            // Çift tıklama ya da sayfayı yenileme aynı maili iki kez göndermesin
            var justNow = DateTime.Now.AddMinutes(-1);
            if (await db.EmailLogs.AnyAsync(x => x.LeadId == id && x.IsSuccess && x.SentAt > justNow)) return Json(new { hata = "Bu firmaya az önce mail gönderildi." });

            var status = cevap ? "Görüşüldü" : "Mail Atıldı";
            return Json(new
            {
                hata = templateId == null
                    ? await sender.PersonalMailAsync(TenantId, setting, lead, MessageSender.Fill(subject, lead), MessageSender.Fill(body, lead), status)
                    : await sender.MailAsync(TenantId, setting, lead, subject, body, templateId, links.SiteUrl(Request), status, single: true)
            });
        }

        /// <summary>sonuc: gec (uygun değil), geri (geçileni sıraya al), istemiyor.</summary>
        [HttpPost]
        public async Task<IActionResult> Result(int id, string? sonuc)
        {
            if (limits.IsLocked(TenantId, UsageKind.Mail)) return StatusCode(403);
            if (await Mine().FirstOrDefaultAsync(x => x.Id == id) is not { } lead) return NotFound();

            if (sonuc == "gec") lead.MailSkippedAt = DateTime.Now;
            else if (sonuc == "geri") lead.MailSkippedAt = null;
            else if (sonuc == "istemiyor") lead.UnsubscribedAt ??= DateTime.Now;
            else return BadRequest();

            await db.SaveChangesAsync();
            return Request.Headers.XRequestedWith == "fetch" ? NoContent() : RedirectToAction("Index");
        }
    }
}
