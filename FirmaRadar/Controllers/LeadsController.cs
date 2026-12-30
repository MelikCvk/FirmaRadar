using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class LeadsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LimitService _limitService;

        public LeadsController(AppDbContext context, LimitService limitService)
        {
            _context = context;
            _limitService = limitService;
        }

        private bool IsSuperAdmin()
        {
            return HttpContext.Session.GetString("Role") == "SuperAdmin";
        }

        private int? CurrentTenantId()
        {
            return HttpContext.Session.GetInt32("TenantId");
        }

        private IQueryable<Lead> GetAuthorizedLeads(bool asNoTracking = true)
        {
            IQueryable<Lead> leads = _context.Leads;

            if (asNoTracking)
                leads = leads.AsNoTracking();

            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                leads = leads.Where(x => x.TenantId == tenantId);
            }

            return leads;
        }

        public const int PageSize = 25;

        private IQueryable<Lead> Filter(string? search, string? status, string? iletisim, string? site)
        {
            var leads = GetAuthorizedLeads();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var text = Text.Fold(search.Trim())!;

                leads = leads.Where(x =>
                    Text.Fold(x.CompanyName)!.Contains(text) ||
                    (x.Phone != null && x.Phone.Contains(text)) ||
                    (x.Email != null && Text.Fold(x.Email)!.Contains(text)) ||
                    (x.City != null && Text.Fold(x.City)!.Contains(text)) ||
                    (x.District != null && Text.Fold(x.District)!.Contains(text)) ||
                    (x.Sector != null && Text.Fold(x.Sector)!.Contains(text)));
            }

            if (!string.IsNullOrWhiteSpace(status))
                leads = leads.Where(x => x.Status == status);

            return IletisimFiltre.Uygula(leads, iletisim, site);
        }

        public IActionResult Index(string? search, string? status, string? sort, string? iletisim, string? site, string? alan, int page = 1)
        {
            ViewBag.Statuses = LeadStatuses.All;

            var leads = Filter(search, status, iletisim, site);

            if (IsSuperAdmin())
            {
                // Sayılar öbür filtrelere göre; alan seçilince liste ona daralır
                var areas = Areas(leads);
                ViewBag.Areas = FirmaAlani.Hepsi.Select(x => (x.Kod, x.Ad, Adet: areas.Count(y => y.Value == x.Kod))).Where(x => x.Adet > 0 || x.Kod == alan).ToList();
                ViewBag.AreaOf = areas;
                ViewBag.Area = alan;
                leads = InArea(leads, areas, alan);
            }

            ViewBag.QueuedEmails = GetAuthorizedLeads().Count(x => x.EmailStatus == EmailStatuses.Queued);
            ViewBag.EmailCandidates = EmailCandidates(GetAuthorizedLeads()).Count();
            var mine = GetAuthorizedLeads();
            var today = DateTime.Today;
            var month = new DateTime(today.Year, today.Month, 1);
            ViewBag.TotalLeads = mine.Count();
            ViewBag.TodayLeads = mine.Count(x => x.CreatedAt >= today);
            ViewBag.ThisMonthLeads = mine.Count(x => x.CreatedAt >= month);
            ViewBag.MailSentLeads = mine.Count(l => _context.EmailLogs.Any(e => e.LeadId == l.Id && e.IsSuccess));
            ViewBag.TrashCount = Trashed().Count();
            ViewBag.Sort = sort ?? "";
            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.Iletisim = iletisim;
            ViewBag.Site = site;

            var total = leads.Count();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Clamp(page, 1, pages);

            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.Pages = pages;

            // Text.Fold: Türkçe harfler doğru sıralansın diye ad küçük harfle karşılaştırılır
            var sorted = sort switch
            {
                "ad" => leads.OrderBy(x => Text.Fold(x.CompanyName)),
                "ad-ters" => leads.OrderByDescending(x => Text.Fold(x.CompanyName)),
                "durum" => leads.OrderBy(x => x.Status),
                "durum-ters" => leads.OrderByDescending(x => x.Status),
                "tarih" => leads.OrderBy(x => x.CreatedAt),
                _ => leads.OrderByDescending(x => x.CreatedAt)
            };

            return View(sorted.ThenByDescending(x => x.Id)
                .Skip((page - 1) * PageSize).Take(PageSize).ToList());
        }

        /// <summary>Yöneticinin kendi firmalarının alanları; müşteri hesaplarının firmaları girmez.</summary>
        private static Dictionary<int, string> Areas(IQueryable<Lead> leads) =>
            leads.Where(x => x.TenantId == null).Select(x => new Lead { Id = x.Id, CompanyName = x.CompanyName, Sector = x.Sector, Website = x.Website, SiteState = x.SiteState, SiteFeatures = x.SiteFeatures })
                .AsEnumerable().ToDictionary(x => x.Id, FirmaAlani.Kod);

        private static IQueryable<Lead> InArea(IQueryable<Lead> leads, Dictionary<int, string> areas, string? alan)
        {
            if (string.IsNullOrEmpty(alan)) return leads;
            var ids = areas.Where(x => x.Value == alan).Select(x => x.Key).ToList();
            return leads.Where(x => ids.Contains(x.Id));
        }

        /// <summary>Alanı elle düzeltir. secim: sitesiz, eksik (site var, ürün yok), var (ürün zaten var), tekrar (siteye yeniden bak).</summary>
        [HttpPost]
        public IActionResult Area(string? firmalar, string? secim, string? alan, [FromServices] SiteAnalizi analiz)
        {
            if (!IsSuperAdmin()) return NotFound();

            var ids = Takip.Secilenler(firmalar);
            var picked = GetAuthorizedLeads(asNoTracking: false).Where(x => x.TenantId == null && ids.Contains(x.Id)).ToList();

            foreach (var x in picked)
            {
                var found = FirmaAlani.Urun(x) switch { "qrmenu" => FirmaAlani.Qr, "randevu" => FirmaAlani.Randevu, _ => null };
                if (secim == "sitesiz") (x.SiteState, x.SiteFeatures) = (FirmaAlani.SiteYok, null);
                else if (secim == "eksik") (x.SiteState, x.SiteFeatures) = (FirmaAlani.Tamam, null);
                else if (secim == "var") (x.SiteState, x.SiteFeatures) = (FirmaAlani.Tamam, found);
                else if (secim == "tekrar") (x.SiteState, x.SiteFeatures) = (null, null);
                else return BadRequest();
            }

            _context.SaveChanges();
            if (secim == "tekrar") analiz.Wake();

            if (picked.Count == 0) TempData["Error"] = "Önce firma seçin.";
            else TempData["Success"] = secim == "tekrar" ? $"{picked.Count} firmanın sitesine yeniden bakılıyor." : $"{picked.Count} firmanın alanı değiştirildi.";
            return RedirectToAction("Index", new { alan });
        }

        private static IQueryable<Lead> EmailCandidates(IQueryable<Lead> leads) =>
            leads.Where(x => x.EmailStatus == null && x.Website != null && x.Website != "" && (x.Email == null || x.Email == ""));

        /// <summary>Sitesi olup e-postası olmayan firmaları arka plandaki e-posta aramasına alır.</summary>
        [HttpPost]
        public IActionResult FindEmails([FromServices] EmailDiscoveryWorker worker)
        {
            var count = EmailCandidates(GetAuthorizedLeads(asNoTracking: false))
                .ExecuteUpdate(s => s.SetProperty(x => x.EmailStatus, EmailStatuses.Queued));

            worker.Wake();

            if (count > 0) TempData["Success"] = $"{count} firmanın sitesinde e-posta aranıyor. Sayfadan ayrılabilirsiniz.";
            else TempData["Error"] = "Sitesi olup e-postası aranmamış firma yok.";

            return RedirectToAction("Index");
        }

        /// <summary>Filtredeki firmaları Excel'in açtığı CSV dosyası olarak indirir.</summary>
        public IActionResult Export(string? search, string? status, string? iletisim, string? site, string? alan)
        {
            var leads = Filter(search, status, iletisim, site);
            if (IsSuperAdmin()) leads = InArea(leads, Areas(leads), alan);
            var csv = new System.Text.StringBuilder("Firma;Telefon;E-posta;Web sitesi;İl;İlçe;Sektör;Adres;Puan;Yorum;Durum;Not;Kayıt tarihi\r\n");

            foreach (var x in leads.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id))
                csv.AppendJoin(';', new[]
                {
                    x.CompanyName, x.Phone, x.Email, x.Website, x.City, x.District, x.Sector, x.Address,
                    x.Rating?.ToString("0.0"), x.ReviewCount?.ToString(), x.Status, x.Notes, x.CreatedAt.ToString("dd.MM.yyyy")
                }.Select(Text.Csv)).Append("\r\n");

            // BOM olmadan Excel Türkçe harfleri bozuk gösterir
            var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"firmalar-{DateTime.Now:yyyy-MM-dd}.csv");
        }

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Statuses = LeadStatuses.All;

            return View(new Lead
            {
                Status = "Yeni"
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Lead lead)
        {
            ViewBag.Statuses = LeadStatuses.All;

            if (!ModelState.IsValid)
                return View(lead);

            if (!_limitService.CanAddLead(CurrentTenantId(), HttpContext.Session.GetString("Role")))
            {
                TempData["Error"] = _limitService.GetLeadLimitMessage(CurrentTenantId());
                return RedirectToAction("Index");
            }

            lead.Id = 0;
            lead.Tenant = null;
            lead.CreatedAt = DateTime.Now;
            lead.EmailStatus = null;
            lead.EmailCheckedAt = null;
            lead.UpdatedAt = null;
            lead.Status = string.IsNullOrWhiteSpace(lead.Status) ? "Yeni" : lead.Status;

            if (!IsSuperAdmin())
                lead.TenantId = CurrentTenantId();

            _context.Leads.Add(lead);
            _context.SaveChanges();

            TempData["Success"] = "Firma başarıyla eklendi.";
            return RedirectToAction("Index");
        }

        public IActionResult Details(int id)
        {
            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            ViewBag.LastMailSentAt = _context.EmailLogs.Where(x => x.LeadId == id && x.IsSuccess).Max(x => (DateTime?)x.SentAt);
            ViewBag.LastSmsSentAt = _context.SmsLogs.Where(x => x.LeadId == id && x.IsSuccess).Max(x => (DateTime?)x.SentAt);
            return View(lead);
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            ViewBag.Statuses = LeadStatuses.All;

            var lead = GetAuthorizedLeads().FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            return View(lead);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Lead lead)
        {
            ViewBag.Statuses = LeadStatuses.All;

            if (!ModelState.IsValid)
                return View(lead);

            var existingLead = GetAuthorizedLeads(asNoTracking: false)
                .FirstOrDefault(x => x.Id == lead.Id);

            if (existingLead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            existingLead.CompanyName = lead.CompanyName;
            existingLead.Phone = lead.Phone;
            existingLead.Email = lead.Email;

            // Site değiştiyse e-posta yeniden aranabilir
            if (existingLead.Website != lead.Website && existingLead.EmailStatus != EmailStatuses.Queued)
                existingLead.EmailStatus = null;

            if (existingLead.Website != lead.Website)
                (existingLead.SiteState, existingLead.SiteFeatures, existingLead.SiteCheckedAt) = (null, null, null);

            existingLead.Website = lead.Website;
            existingLead.Address = lead.Address;
            existingLead.City = lead.City;
            existingLead.District = lead.District;
            existingLead.Sector = lead.Sector;
            var status = string.IsNullOrWhiteSpace(lead.Status) ? "Yeni" : lead.Status;
            if (existingLead.Status != status) existingLead.FollowUpAt = null; // eski duruma ait takip günü kalmasın
            existingLead.Status = status;
            existingLead.Notes = lead.Notes;
            existingLead.UpdatedAt = DateTime.Now;

            _context.SaveChanges();

            TempData["Success"] = "Firma güncellendi.";
            return RedirectToAction("Index");
        }

        /// <summary>sonuc: acmadi (yarın yine ara), gorusuldu, teklif (istedi, yarın takip et), musteri, ilgilenmedi, tarih (o gün ara), gerekyok (hatırlatmayı kapat).</summary>
        [HttpPost]
        public IActionResult FollowUp(int id, string? sonuc, DateOnly? tarih, string? donus)
        {
            var lead = GetAuthorizedLeads(asNoTracking: false).FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            var back = donus == "panel" ? RedirectToAction("Index", "Home") : RedirectToAction("Details", new { id });

            if (sonuc == "tarih" && (tarih == null || tarih < today || tarih > today.AddYears(1)))
            {
                TempData["Error"] = "Bugün ya da sonrası için bir gün seçin.";
                return back;
            }

            // Görüşülmüş ya da teklif verilmiş firma "Aranacak"a geri düşmez; günü gelince yine arama listesine girer
            var early = lead.Status is not ("Görüşüldü" or "Teklif Gönderildi" or "Müşteri Oldu");
            var tomorrow = DateTime.Today.AddDays(1);
            string? note;

            switch (sonuc)
            {
                case "acmadi":
                    (lead.FollowUpAt, note) = (tomorrow, "Arandı, açmadı");
                    if (early) lead.Status = "Aranacak";
                    break;
                case "tarih":
                    (lead.FollowUpAt, note) = (tarih!.Value.ToDateTime(TimeOnly.MinValue), $"{tarih:dd.MM.yyyy} günü aranacak");
                    if (early) lead.Status = "Aranacak";
                    break;
                case "gorusuldu":
                    (lead.FollowUpAt, note) = (null, "Görüşüldü");
                    if (early) lead.Status = "Görüşüldü";
                    break;
                case "teklif":
                    (lead.FollowUpAt, note) = (tomorrow, "Teklif istedi");
                    if (early) lead.Status = "Görüşüldü";
                    break;
                case "musteri":
                    (lead.FollowUpAt, lead.Status, note) = (null, "Müşteri Oldu", "Müşteri oldu");
                    break;
                case "ilgilenmedi":
                    (lead.FollowUpAt, lead.Status, note) = (null, "İlgilenmedi", "İlgilenmedi");
                    break;
                case "gerekyok":
                    (lead.FollowUpAt, note) = (null, null);
                    break;
                default:
                    return BadRequest();
            }

            if (note != null) lead.Notes = $"{lead.Notes?.TrimEnd()}\n{today:dd.MM.yyyy}: {note}.".TrimStart();
            lead.UpdatedAt = DateTime.Now;
            _context.SaveChanges();

            TempData["Success"] = $"{lead.CompanyName}: " + sonuc switch
            {
                "acmadi" => "yarın yeniden aranacak.",
                "tarih" => $"{tarih:dd.MM.yyyy} günü aranacak.",
                "teklif" => "teklif istedi, yarın listenizde.",
                "gerekyok" => "hatırlatma kapatıldı.",
                _ => note!.ToLower(new System.Globalization.CultureInfo("tr-TR")) + "."
            };
            return back;
        }

        /// <summary>Firma telefonla ya da yüz yüze "bana yazmayın" derse elle işaretlenir.</summary>
        [HttpPost]
        public IActionResult Unsubscribe(int id)
        {
            var lead = GetAuthorizedLeads(asNoTracking: false).FirstOrDefault(x => x.Id == id);

            if (lead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            lead.UnsubscribedAt ??= DateTime.Now;
            _context.SaveChanges();

            TempData["Success"] = "Bu firmaya artık mail ve SMS gönderilmeyecek.";
            return RedirectToAction("Details", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var existingLead = GetAuthorizedLeads(asNoTracking: false)
                .FirstOrDefault(x => x.Id == id);

            if (existingLead == null)
            {
                TempData["Error"] = "Firma bulunamadı.";
                return RedirectToAction("Index");
            }

            existingLead.DeletedAt = DateTime.Now;
            _context.SaveChanges();

            TempData["Success"] = "Firma çöp kutusuna taşındı. 30 gün içinde geri alabilirsiniz.";
            return RedirectToAction("Index");
        }

        private IQueryable<Lead> Trashed()
        {
            var superAdmin = IsSuperAdmin();
            var tenantId = CurrentTenantId();
            return _context.Leads.IgnoreQueryFilters().Where(x => x.DeletedAt != null && (superAdmin || x.TenantId == tenantId));
        }

        public IActionResult Trash() => View(Trashed().AsNoTracking().OrderByDescending(x => x.DeletedAt).Take(500).ToList());

        [HttpPost]
        public IActionResult Restore(int id)
        {
            var lead = Trashed().FirstOrDefault(x => x.Id == id);

            if (lead == null)
                TempData["Error"] = "Firma çöp kutusunda bulunamadı.";
            else if (lead.GooglePlaceId != null && _context.Leads.Any(x => x.TenantId == lead.TenantId && x.GooglePlaceId == lead.GooglePlaceId))
                TempData["Error"] = "Bu firma listenizde zaten var.";
            else if (!IsSuperAdmin() && !_limitService.CanAddLead(lead.TenantId, null))
                TempData["Error"] = _limitService.GetLeadLimitMessage(lead.TenantId);
            else
            {
                lead.DeletedAt = null;
                _context.SaveChanges();
                TempData["Success"] = $"{lead.CompanyName} geri alındı.";
            }

            return RedirectToAction("Trash");
        }

        [HttpPost]
        public IActionResult Purge(int id)
        {
            var deleted = Trashed().Where(x => x.Id == id).ExecuteDelete();
            TempData[deleted > 0 ? "Success" : "Error"] = deleted > 0 ? "Firma kalıcı olarak silindi." : "Firma çöp kutusunda bulunamadı.";
            return RedirectToAction("Trash");
        }
    }
}