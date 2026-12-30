using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    /// <summary>
    /// Hazır mesajı WhatsApp'ta açar; göndermeyi kullanıcı kendi hattından yapar ve sonucu burada işaretler.
    /// Otomatik gönderim bilerek yok: WhatsApp gayriresmi toplu gönderimde numarayı kapatır.
    /// </summary>
    public class WhatsAppController(AppDbContext db, LimitService limits) : Controller
    {
        public const string Sent = "Sent", None = "None", Skip = "Skip";
        public const int PageSize = 30, DailyAdvice = 15;

        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        // Yönetici de yalnızca kendi eklediği firmalara yazar
        private IQueryable<Lead> Mine()
        {
            var tenantId = TenantId;
            return db.Leads.Where(x => x.TenantId == tenantId);
        }

        public async Task<IActionResult> Index(string? sektor = null, int? firma = null, string? kim = null, string? firmalar = null, string? tur = null, string? alan = null)
        {
            var leads = await Mine().AsNoTracking().Where(x => x.Phone != null && x.Phone != "").OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).ToListAsync();

            // Aynı numara birden çok firmada olabilir: birine yazıldıysa ya da biri istemediyse diğeri de sıraya girmez
            var closed = leads.Where(x => x.WhatsAppAt != null || x.UnsubscribedAt != null).Select(x => Phone.ToMobile(x.Phone)).Where(x => x != null).ToHashSet();
            var queue = leads.Where(x => Phone.ToMobile(x.Phone) is { } no && !closed.Contains(no) && x.Status is not ("Müşteri Oldu" or "İlgilenmedi"))
                .DistinctBy(x => Phone.ToMobile(x.Phone)).ToList();

            // E-postası olana mail gider; WhatsApp varsayılan olarak yalnızca telefonu olanlar içindir
            var all = kim == "hepsi";
            ViewBag.All = all;
            ViewBag.WithEmail = queue.Count(x => !string.IsNullOrWhiteSpace(x.Email));
            if (!all) queue = queue.Where(x => string.IsNullOrWhiteSpace(x.Email)).ToList();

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

            // Firma sayfasından gelindiyse o firma en başta; daha önce yazılmış olsa da açılır
            if (firma != null && leads.FirstOrDefault(x => x.Id == firma && x.UnsubscribedAt == null && Phone.ToMobile(x.Phone) != null) is { } first)
                queue = queue.Where(x => x.Id != first.Id).Prepend(first).ToList();

            // Firmalarım'dan ya da panelden seçilenler: yalnızca onlar, daha önce yazılmış olsa da
            var picked = Takip.Secilenler(firmalar);
            if (picked.Count > 0)
                queue = leads.Where(x => picked.Contains(x.Id) && x.UnsubscribedAt == null && Phone.ToMobile(x.Phone) != null).DistinctBy(x => Phone.ToMobile(x.Phone)).ToList();
            ViewBag.Picked = picked.Count;
            ViewBag.Reminder = tur == "hatirlatma";

            var tenantId = TenantId;
            ViewBag.Total = queue.Count;
            ViewBag.Today = leads.Count(x => x.WhatsAppResult == Sent && x.WhatsAppAt >= DateTime.Today);
            ViewBag.History = leads.Where(x => x.WhatsAppAt != null).OrderByDescending(x => x.WhatsAppAt).Take(50).ToList();
            ViewBag.Templates = await db.SmsTemplates.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.TemplateName).ToListAsync();
            return View(queue.Take(PageSize).ToList());
        }

        /// <summary>sonuc: gonderildi, yok (numarada WhatsApp yok), gec (ürüne ihtiyacı yok), cevap (cevap verdi, ikinci mesaj gitti), istemiyor, geri (işareti kaldır).</summary>
        [HttpPost]
        public async Task<IActionResult> Result(int id, string? sonuc)
        {
            if (limits.IsLocked(TenantId, UsageKind.Sms)) return StatusCode(403);
            if (await Mine().FirstOrDefaultAsync(x => x.Id == id) is not { } lead) return NotFound();

            switch (sonuc)
            {
                case "gonderildi":
                    if (lead.UnsubscribedAt != null) return BadRequest();
                    (lead.WhatsAppAt, lead.WhatsAppResult) = (DateTime.Now, Sent);
                    LeadStatuses.MarkContacted(lead, "WhatsApp Yazıldı");
                    break;
                case "yok":
                    (lead.WhatsAppAt, lead.WhatsAppResult) = (DateTime.Now, None);
                    break;
                case "gec":
                    (lead.WhatsAppAt, lead.WhatsAppResult) = (DateTime.Now, Skip);
                    break;
                case "cevap":
                    if (lead.UnsubscribedAt != null) return BadRequest();
                    LeadStatuses.MarkContacted(lead, "Görüşüldü");
                    break;
                case "istemiyor":
                    lead.UnsubscribedAt ??= DateTime.Now;
                    break;
                case "geri":
                    (lead.WhatsAppAt, lead.WhatsAppResult) = (null, null);
                    if (lead.Status == "WhatsApp Yazıldı") (lead.Status, lead.FollowUpAt) = ("Yeni", null);
                    break;
                default:
                    return BadRequest();
            }

            await db.SaveChangesAsync();
            return Request.Headers.XRequestedWith == "fetch" ? NoContent() : RedirectToAction("Index");
        }
    }
}
