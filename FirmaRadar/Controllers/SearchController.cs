using Microsoft.EntityFrameworkCore;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SearchController : Controller
    {
        /// <summary>Her ilçe × sektör ayrı ve ücretli bir Google aramasıdır.</summary>
        public const int MaxCallsPerSearch = 30;

        private readonly GooglePlacesService _googlePlacesService;
        private readonly AppDbContext _context;
        private readonly LimitService _limitService;
        private readonly ILogger<SearchController> _logger;
        private readonly GoogleQuota _quota;
        private readonly AcikVeri _acikVeri;

        public SearchController(GooglePlacesService googlePlacesService, AppDbContext context, LimitService limitService, ILogger<SearchController> logger, GoogleQuota quota, AcikVeri acikVeri)
        {
            _acikVeri = acikVeri;
            _quota = quota;
            _googlePlacesService = googlePlacesService;
            _context = context;
            _limitService = limitService;
            _logger = logger;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        /// <summary>Deneme hesabında her arama en çok bu kadar firma getirir.</summary>
        public const int TrialResults = 10;

        /// <summary>Listede olan firma yeniden gösterilmez; aynı firma iki kez kaydedilmez. İki kaynağın kimlikleri farklıdır, bu yüzden telefona da bakılır.</summary>
        private class Kayitlilar(IEnumerable<(string? Id, string? Telefon)> firmalar)
        {
            private readonly HashSet<string> _anahtarlar = firmalar.SelectMany(x => Anahtar(x.Id, x.Telefon)).ToHashSet();
            public static IEnumerable<string> Anahtar(string? id, string? telefon)
            {
                if (!string.IsNullOrWhiteSpace(id)) yield return id;
                if (AcikVeri.Rakam(telefon) is { Length: 10 } no) yield return "tel:" + no;
            }
            public bool Var(string? id, string? telefon) => Anahtar(id, telefon).Any(_anahtarlar.Contains);
            /// <summary>Birlikte seçilip kaydedilenler arasında telefona bakılmaz; aynı santrali kullanan şubeler eksik kalmasın.</summary>
            public void Ekle(string id) => _anahtarlar.Add(id);
        }

        private Kayitlilar Saved()
        {
            var tenantId = CurrentTenantId();
            return new(_context.Leads.Where(x => x.TenantId == tenantId).Select(x => new { x.GooglePlaceId, x.Phone }).AsEnumerable().Select(x => (x.GooglePlaceId, x.Phone)));
        }

        /// <summary>Türkiye adresleri mahalleyle başlar; bulunan adreslerden, ayrıca taranabilecek mahalleler çıkarılır.</summary>
        private static List<string> Neighborhoods(IEnumerable<PlaceResult> places, List<string> searched) => places
            .Select(x => x.Address?.Split(','))
            .Where(x => x is { Length: >= 3 })
            .Select(x => System.Text.RegularExpressions.Regex.Replace(x![0].Trim(), @"\s+(Mah\.?|Mh\.?|Mahallesi)$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .Where(x => x.Length is > 2 and < 40 && !x.Any(char.IsDigit) && !System.Text.RegularExpressions.Regex.IsMatch(x, @"\b(Cd|Cad|Caddesi|Sk|Sok|Sokak|Sokağı|Blv|Bulvarı|No)\b\.?", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .GroupBy(x => x, StringComparer.CurrentCultureIgnoreCase)
            .Where(g => !searched.Contains(g.Key, StringComparer.CurrentCultureIgnoreCase))
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(20).Select(g => g.Key).ToList();

        private void LoadSectorViewBag()
        {
            if (IsSuperAdmin()) ViewBag.GoogleQuota = _quota;
            var acik = _acikVeri.Bilgi;
            ViewBag.AcikVeri = acik;
            ViewBag.Source = acik != null ? "acik" : "google";
            ViewBag.Depth = IsSuperAdmin() ? GooglePlacesService.MaxPages : 1;
            ViewBag.Trial = _limitService.GetPlan(CurrentTenantId())?.IsTrial == true;
            ViewBag.Sectors = _context.SectorOptions
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .AsEnumerable()
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Category) ? "Diğer" : x.Category)
                .ToList();
        }

        [HttpGet]
        public IActionResult Index()
        {
            LoadSectorViewBag();

            ViewBag.Country = "Türkiye";
            ViewBag.CountryPlaceId = "TR";
            ViewBag.City = (ViewBag.AcikVeri as AcikVeri.Dosya)?.Il ?? "";
            ViewBag.SelectedDistricts = new List<string>();
            ViewBag.Neighborhood = "";
            ViewBag.SelectedSectors = new List<string>();
            ViewBag.CustomSector = "";

            return View(new List<PlaceResult>());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            string country,
            string countryPlaceId,
            string? city,
            List<string>? selectedDistricts,
            string? neighborhood,
            List<string>? selectedSectors,
            string? customSector,
            int depth = 1,
            string? source = null,
            string? iletisim = null,
            string? site = null)
        {
            LoadSectorViewBag();
            ViewBag.Source = source is "acik" or "google" ? source : ViewBag.Source;
            ViewBag.Iletisim = iletisim;
            ViewBag.Site = site;
            var pages = ViewBag.Trial ? 1 : Math.Clamp(depth, 1, GooglePlacesService.MaxPages);
            ViewBag.Depth = pages;
            SetSearchViewBags(country, countryPlaceId, city, selectedDistricts, neighborhood, selectedSectors, customSector);

            if (string.IsNullOrWhiteSpace(country) || string.IsNullOrWhiteSpace(countryPlaceId))
            {
                ViewBag.ApiError = "Lütfen ülke seçin.";
                return View(new List<PlaceResult>());
            }

            var sectorsToSearch = BuildSectorList(selectedSectors, customSector);

            if (!sectorsToSearch.Any())
            {
                ViewBag.ApiError = "Lütfen en az bir sektör seçin.";
                return View(new List<PlaceResult>());
            }

            if (ViewBag.Source == "acik")
                return View(AcikAra(countryPlaceId, city, selectedDistricts, neighborhood, sectorsToSearch, iletisim, site));

            var districtsToSearch = BuildDistrictList(selectedDistricts);

            var neighborhoods = (neighborhood ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();

            if (neighborhoods.Count > 1 && districtsToSearch.Count > 1)
            {
                ViewBag.ApiError = "Birden fazla mahalle yazdığınızda tek ilçe seçin.";
                return View(new List<PlaceResult>());
            }

            var searches = (from d in districtsToSearch
                            from n in neighborhoods.Count > 0 ? neighborhoods.Cast<string?>() : [null]
                            from s in sectorsToSearch
                            select (District: d, Neighborhood: n, Sector: s)).ToList();

            if (searches.Count > MaxCallsPerSearch)
            {
                ViewBag.ApiError = $"Bu seçim {searches.Count} ayrı arama gerektiriyor; tek seferde en fazla {MaxCallsPerSearch} yapılabilir. İlçe, mahalle veya sektör sayısını azaltın{(ViewBag.AcikVeri != null ? "; İstanbul için Ücretsiz aramada bu sınır yok" : "")}.";
                return View(new List<PlaceResult>());
            }

            if (!_googlePlacesService.IsConfigured)
            {
                ViewBag.ApiError = "Firma arama henüz açılmadı (Google anahtarı tanımlı değil).";
                return View(new List<PlaceResult>());
            }

            var left = await _quota.RemainingAsync(!IsSuperAdmin());
            if (left < searches.Count * pages)
            {
                ViewBag.ApiError = IsSuperAdmin()
                    ? $"Bu arama en çok {searches.Count * pages} Google isteği kullanır, bu ayki sınırdan {left} istek kaldı. Daha az ilçe ya da sektör seçin veya 20 firmalık aramayı kullanın. Sınır her ay başında yenilenir."
                    : left == 0 ? "Firma arama bu ay için doldu, ay başında yeniden açılacak. Arama hakkınız düşmedi."
                    : "Bu arama şu an için çok geniş. Daha az ilçe ya da sektör seçin; arama hakkınız düşmedi.";
                return View(new List<PlaceResult>());
            }

            if (!await _limitService.TryConsumeAsync(CurrentTenantId(), UsageKind.Search, searches.Count * pages))
            {
                ViewBag.ApiError = $"Bu arama en çok {searches.Count * pages} arama hakkı gerektiriyor ve bu ayki hakkınız yetmiyor.";
                return View(new List<PlaceResult>());
            }

            var finalResults = new List<PlaceResult>();
            var found = new List<PlaceResult>();
            var seenPlaceIds = new HashSet<string>();
            var admin = IsSuperAdmin();
            var saved = Saved();
            int failed = 0, used = 0, hidden = 0;
            string? reason = null;

            // Google'a aynı anda en fazla 10 istek
            foreach (var group in searches.Chunk(10))
            {
                var responses = await Task.WhenAll(group.Select(async x =>
                {
                    try
                    {
                        var (results, count) = await _googlePlacesService.SearchPlacesAsync(
                            country.Trim(), city?.Trim(), x.District, x.Neighborhood, x.Sector, ViewBag.Trial ? TrialResults : GooglePlacesService.PageSize, pages, !admin);
                        return (x.District, x.Neighborhood, x.Sector, Results: (List<PlaceResult>?)results, Pages: count, Reason: (string?)null);
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
                    {
                        _logger.LogError(ex, "Google araması başarısız");
                        return (x.District, x.Neighborhood, x.Sector, Results: null, Pages: 0, Reason: (ex as GoogleSearchException)?.Reason ?? (ex is GoogleQuotaException ? "Bu ayki Google sınırı doldu; ay başında yenilenir." : null) ?? "Google'a ulaşılamadı ya da yanıt gecikti.");
                    }
                }));

                foreach (var (district, place, sector, results, count, why) in responses)
                {
                    used += count;
                    reason ??= why;
                    if (results == null)
                    {
                        failed++;
                        continue;
                    }

                    foreach (var item in results)
                    {
                        if (string.IsNullOrWhiteSpace(item.PlaceId))
                            continue;

                        if (!seenPlaceIds.Add(item.PlaceId))
                            continue;

                        if (saved.Var(item.PlaceId, item.Phone))
                        {
                            hidden++;
                            found.Add(item);
                            continue;
                        }

                        item.SearchSector = sector;
                        item.SearchDistrict = BuildDistrictText(district, place);

                        found.Add(item);
                        finalResults.Add(item);
                    }
                }
            }

            // Yapılmayan arama ve Google'ın vermediği sayfa haktan düşmez
            if (used < searches.Count * pages)
                await _limitService.RefundAsync(CurrentTenantId(), UsageKind.Search, searches.Count * pages - used);

            ViewBag.Hidden = hidden;
            ViewBag.Neighborhoods = countryPlaceId == "TR" ? Neighborhoods(found, neighborhoods) : new List<string>();

            if (failed > 0)
                ViewBag.ApiError = failed == searches.Count
                    ? IsSuperAdmin() ? reason : "Firma arama şu an yapılamıyor. Arama hakkınız düşmedi; biraz sonra tekrar deneyin."
                    : $"{searches.Count} aramadan {failed} tanesi yapılamadı; aşağıdaki liste eksik olabilir.";

            if (!finalResults.Any())
            {
                if (hidden == 0) ViewBag.ApiError ??= "Bu konum ve sektörler için sonuç bulunamadı.";
                return View(new List<PlaceResult>());
            }

            return View(finalResults);
        }

        /// <summary>Kendi sunucumuzdaki açık veriden arar: Google isteği yapmaz, arama hakkı düşürmez.</summary>
        private List<PlaceResult> AcikAra(string ulkeKodu, string? city, List<string>? districts, string? neighborhood, List<string> sektorler, string? iletisim, string? site)
        {
            List<PlaceResult> Hata(string metin) { ViewBag.ApiError = metin; return []; }

            if (_acikVeri.Bilgi is not { } veri)
                return Hata("Ücretsiz firma verisi şu an yenileniyor. Biraz sonra tekrar deneyin.");
            if (ulkeKodu != "TR" || (!string.IsNullOrWhiteSpace(city) && AcikVeriSektor.Sade(city) != AcikVeriSektor.Sade(veri.Il)))
                return Hata($"Ücretsiz arama şu an yalnızca {veri.Il} için var. Başka bir yer için kaynağı Google Haritalar yapın.");
            ViewBag.City = veri.Il;

            var ilceler = BuildDistrictList(districts).OfType<string>().ToList();
            var bilinen = veri.Ilceler.Select(AcikVeriSektor.Sade).ToHashSet();
            var olmayan = ilceler.Where(x => !bilinen.Contains(AcikVeriSektor.Sade(x))).ToList();
            if (olmayan.Count > 0)
                return Hata($"{veri.Il} içinde bu ilçe bulunamadı: {string.Join(", ", olmayan)}. Mahalle adını Mahalle kutusuna yazın.");

            var mahalleler = (neighborhood ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            var kayitli = Saved();
            var hepsi = !_context.SectorOptions.Where(x => x.IsActive).Select(x => x.Name).AsEnumerable().Except(sektorler).Any();
            var sonuc = _acikVeri.Ara(veri, ilceler, mahalleler, sektorler, hepsi, iletisim, site, ViewBag.Trial ? TrialResults : AcikVeri.EnCok, kayitli.Var);

            ViewBag.Hidden = sonuc.Gizli;
            ViewBag.Total = sonuc.Toplam;
            ViewBag.Neighborhoods = mahalleler.Count == 0 ? sonuc.Mahalleler : [];
            if (sonuc.Toplam == 0 && sonuc.Gizli == 0)
                return Hata(IletisimFiltre.Sql(iletisim, site) == "" ? "Bu konum ve sektörler için sonuç bulunamadı." : "Bu filtrelere uyan firma bulunamadı. İletişim ya da internet sitesi filtresini Hepsi yapıp tekrar deneyin.");
            return sonuc.Firmalar;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveSelected(
            [FromServices] EmailDiscoveryWorker worker,
            List<PlaceResult> places,
            List<int>? selectedIndexes,
            string country,
            string countryPlaceId,
            string? city,
            List<string>? selectedDistricts,
            string? neighborhood,
            List<string>? selectedSectors,
            string? customSector,
            string saveMode,
            string? source = null,
            string? iletisim = null,
            string? site = null)
        {
            LoadSectorViewBag();
            ViewBag.Source = source is "acik" or "google" ? source : ViewBag.Source;
            ViewBag.Iletisim = iletisim;
            ViewBag.Site = site;
            SetSearchViewBags(country, countryPlaceId, city, selectedDistricts, neighborhood, selectedSectors, customSector);

            if (places == null || !places.Any())
            {
                TempData["Error"] = "Kaydedilecek firma bulunamadı.";
                return View("Index", new List<PlaceResult>());
            }

            List<PlaceResult> selectedPlaces;

            if (saveMode == "all")
            {
                selectedPlaces = places;
            }
            else
            {
                if (selectedIndexes == null || !selectedIndexes.Any())
                {
                    TempData["Error"] = "Lütfen kaydetmek istediğiniz firmaları seçin.";
                    return View("Index", places);
                }

                selectedPlaces = selectedIndexes
                    .Where(i => i >= 0 && i < places.Count)
                    .Select(i => places[i])
                    .ToList();
            }

            var tenantId = CurrentTenantId();
            var role = HttpContext.Session.GetString("Role");

            int savedCount = 0, withEmail = 0;
            int skippedCount = 0;
            int limitBlockedCount = 0;
            var remaining = _limitService.RemainingLeads(tenantId, role);
            // Çöp kutusundaki firma yeniden kaydedilirse eski kaydı geri gelir; notu ve "ileti istemiyor" bilgisi kaybolmaz
            var trashed = _context.Leads.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.DeletedAt != null)
                .AsEnumerable().SelectMany(x => Kayitlilar.Anahtar(x.GooglePlaceId, x.Phone).Select(k => (k, x))).GroupBy(x => x.k).ToDictionary(x => x.Key, x => x.First().x);
            var existing = Saved();

            foreach (var place in selectedPlaces)
            {
                if (string.IsNullOrWhiteSpace(place.PlaceId))
                {
                    skippedCount++;
                    continue;
                }

                if (existing.Var(place.PlaceId, place.Phone))
                {
                    skippedCount++;
                    continue;
                }

                if (savedCount >= remaining)
                {
                    limitBlockedCount++;
                    continue;
                }

                if (Kayitlilar.Anahtar(place.PlaceId, place.Phone).Select(trashed.GetValueOrDefault).FirstOrDefault(x => x != null) is { } old)
                {
                    old.DeletedAt = null;
                    existing.Ekle(place.PlaceId);
                    savedCount++;
                    continue;
                }

                var email = place.Email?.Trim() is { Length: > 0 and <= 150 } e && MimeKit.MailboxAddress.TryParse(e, out var adres) && adres.Address == e && e.Contains('@') ? e : null;
                var lead = new Lead
                {
                    TenantId = IsSuperAdmin() ? null : tenantId,
                    CompanyName = Text.Cut(place.CompanyName, 250) ?? "Firma adı bulunamadı",
                    Phone = Text.Cut(place.Phone, 50),
                    Email = email,
                    Website = Text.CutUrl(place.Website, 250),
                    Address = Text.Cut(place.Address, 500),
                    GooglePlaceId = Text.Cut(place.PlaceId, 250),
                    GoogleMapsUrl = Text.CutUrl(place.GoogleMapsUrl, 500),
                    Rating = place.Rating,
                    ReviewCount = place.ReviewCount,
                    City = Text.Cut(city, 100),
                    District = Text.Cut(place.SearchDistrict, 100),
                    Sector = Text.Cut(place.SearchSector ?? customSector, 100),
                    Status = "Yeni",
                    EmailStatus = email != null ? EmailStatuses.Found : string.IsNullOrWhiteSpace(place.Website) ? null : EmailStatuses.Queued,
                    CreatedAt = DateTime.Now
                };

                _context.Leads.Add(lead);
                existing.Ekle(place.PlaceId);

                savedCount++;
                if (email != null) withEmail++;
            }

            _context.SaveChanges();
            worker.Wake();
            HttpContext.RequestServices.GetRequiredService<SiteAnalizi>().Wake();

            TempData["Success"] = $"{savedCount} firma kaydedildi. {(skippedCount > 0 ? $"{skippedCount} firma zaten listenizdeydi. " : "")}{(withEmail > 0 ? $"{withEmail} tanesinin e-postası hazır. " : "")}Sitesi olup e-postası olmayanlarda e-posta aranıyor.";

            if (limitBlockedCount > 0)
                TempData["Error"] = $"{limitBlockedCount} firma paket limiti nedeniyle kaydedilemedi.";

            // Kaydedilenler ekrandan düşer, kalanlar seçilebilir durur
            ModelState.Clear();
            return View("Index", places.Where(x => !existing.Var(x.PlaceId, x.Phone)).ToList());
        }

        private List<string?> BuildDistrictList(List<string>? selectedDistricts)
        {
            if (selectedDistricts == null || !selectedDistricts.Any())
                return new List<string?> { null };

            return selectedDistricts
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct()
                .Cast<string?>()
                .ToList();
        }

        private List<string> BuildSectorList(List<string>? selectedSectors, string? customSector)
        {
            var sectors = new List<string>();

            if (selectedSectors != null)
            {
                sectors.AddRange(selectedSectors);
            }

            if (!string.IsNullOrWhiteSpace(customSector))
                sectors.Add(customSector.Trim());

            return sectors
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();
        }

        private void SetSearchViewBags(
            string? country,
            string? countryPlaceId,
            string? city,
            List<string>? selectedDistricts,
            string? neighborhood,
            List<string>? selectedSectors,
            string? customSector)
        {
            ViewBag.Country = country;
            ViewBag.CountryPlaceId = countryPlaceId;
            ViewBag.City = city;
            ViewBag.SelectedDistricts = selectedDistricts ?? new List<string>();
            ViewBag.Neighborhood = neighborhood;
            ViewBag.SelectedSectors = selectedSectors ?? new List<string>();
            ViewBag.CustomSector = customSector;
        }

        private string? BuildDistrictText(string? district, string? neighborhood)
        {
            if (string.IsNullOrWhiteSpace(district) && string.IsNullOrWhiteSpace(neighborhood))
                return null;

            if (string.IsNullOrWhiteSpace(neighborhood))
                return district;

            if (string.IsNullOrWhiteSpace(district))
                return neighborhood;

            return $"{district} / {neighborhood}";
        }
    }
}