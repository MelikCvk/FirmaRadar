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

        public SearchController(GooglePlacesService googlePlacesService, AppDbContext context, LimitService limitService, ILogger<SearchController> logger)
        {
            _googlePlacesService = googlePlacesService;
            _context = context;
            _limitService = limitService;
            _logger = logger;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        /// <summary>Deneme hesabında her arama en çok bu kadar firma getirir.</summary>
        public const int TrialResults = 10;

        private void LoadSectorViewBag()
        {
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
            ViewBag.City = "";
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
            string? customSector)
        {
            LoadSectorViewBag();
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

            var districtsToSearch = BuildDistrictList(selectedDistricts);

            var searches = districtsToSearch.SelectMany(d => sectorsToSearch.Select(s => (District: d, Sector: s))).ToList();

            if (searches.Count > MaxCallsPerSearch)
            {
                ViewBag.ApiError = $"Bu seçim {searches.Count} ayrı arama gerektiriyor; tek seferde en fazla {MaxCallsPerSearch} yapılabilir. İlçe veya sektör sayısını azaltın.";
                return View(new List<PlaceResult>());
            }

            if (!_googlePlacesService.IsConfigured)
            {
                ViewBag.ApiError = "Firma arama henüz açılmadı (Google anahtarı tanımlı değil).";
                return View(new List<PlaceResult>());
            }

            if (!await _limitService.TryConsumeAsync(CurrentTenantId(), UsageKind.Search, searches.Count))
            {
                ViewBag.ApiError = $"Bu arama {searches.Count} arama hakkı gerektiriyor ve bu ayki hakkınız yetmiyor.";
                return View(new List<PlaceResult>());
            }

            var finalResults = new List<PlaceResult>();
            var seenPlaceIds = new HashSet<string>();
            var failed = 0;

            // Google'a aynı anda en fazla 5 istek
            foreach (var group in searches.Chunk(5))
            {
                var responses = await Task.WhenAll(group.Select(async x =>
                {
                    try
                    {
                        return (x.District, x.Sector, Results: (List<PlaceResult>?)await _googlePlacesService.SearchPlacesAsync(
                            country.Trim(), city?.Trim(), x.District, neighborhood?.Trim(), x.Sector, ViewBag.Trial ? TrialResults : 20));
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
                    {
                        _logger.LogError(ex, "Google araması başarısız");
                        return (x.District, x.Sector, Results: null);
                    }
                }));

                foreach (var (district, sector, results) in responses)
                {
                    if (results == null)
                    {
                        failed++;
                        continue;
                    }

                    foreach (var item in results)
                    {
                        if (string.IsNullOrWhiteSpace(item.PlaceId))
                            continue;

                        if (seenPlaceIds.Contains(item.PlaceId))
                            continue;

                        item.SearchSector = sector;
                        item.SearchDistrict = district;

                        seenPlaceIds.Add(item.PlaceId);
                        finalResults.Add(item);
                    }
                }
            }

            if (failed > 0)
                ViewBag.ApiError = failed == searches.Count
                    ? "Google araması şu an yapılamıyor. Biraz sonra tekrar deneyin."
                    : $"{searches.Count} aramadan {failed} tanesi yapılamadı; aşağıdaki liste eksik olabilir.";

            if (!finalResults.Any())
            {
                ViewBag.ApiError ??= "Bu konum ve sektörler için sonuç bulunamadı.";
                return View(new List<PlaceResult>());
            }

            return View(finalResults);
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
            string saveMode)
        {
            LoadSectorViewBag();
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

            int savedCount = 0;
            int skippedCount = 0;
            int limitBlockedCount = 0;
            var remaining = _limitService.RemainingLeads(tenantId, role);
            // Çöp kutusundaki firma yeniden kaydedilirse eski kaydı geri gelir; notu ve "ileti istemiyor" bilgisi kaybolmaz
            var ids = selectedPlaces.Select(x => x.PlaceId).ToList();
            var trashed = _context.Leads.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.DeletedAt != null && ids.Contains(x.GooglePlaceId!))
                .AsEnumerable().GroupBy(x => x.GooglePlaceId!).ToDictionary(x => x.Key, x => x.First());
            var existing = _context.Leads.Where(x => x.TenantId == tenantId && x.GooglePlaceId != null).Select(x => x.GooglePlaceId!).ToHashSet();

            foreach (var place in selectedPlaces)
            {
                if (string.IsNullOrWhiteSpace(place.PlaceId))
                {
                    skippedCount++;
                    continue;
                }

                if (existing.Contains(place.PlaceId))
                {
                    skippedCount++;
                    continue;
                }

                if (savedCount >= remaining)
                {
                    limitBlockedCount++;
                    continue;
                }

                if (trashed.TryGetValue(place.PlaceId, out var old))
                {
                    old.DeletedAt = null;
                    existing.Add(place.PlaceId);
                    savedCount++;
                    continue;
                }

                var lead = new Lead
                {
                    TenantId = IsSuperAdmin() ? null : tenantId,
                    CompanyName = Text.Cut(place.CompanyName, 250) ?? "Firma adı bulunamadı",
                    Phone = Text.Cut(place.Phone, 50),
                    Website = Text.CutUrl(place.Website, 250),
                    Address = Text.Cut(place.Address, 500),
                    GooglePlaceId = Text.Cut(place.PlaceId, 250),
                    GoogleMapsUrl = Text.CutUrl(place.GoogleMapsUrl, 500),
                    Rating = place.Rating,
                    ReviewCount = place.ReviewCount,
                    City = Text.Cut(city, 100),
                    District = Text.Cut(BuildDistrictText(place.SearchDistrict, neighborhood), 100),
                    Sector = Text.Cut(place.SearchSector ?? customSector, 100),
                    Status = "Yeni",
                    EmailStatus = string.IsNullOrWhiteSpace(place.Website) ? null : EmailStatuses.Queued,
                    CreatedAt = DateTime.Now
                };

                _context.Leads.Add(lead);
                existing.Add(place.PlaceId);

                savedCount++;
            }

            _context.SaveChanges();
            worker.Wake();

            TempData["Success"] = $"{savedCount} firma kaydedildi. {skippedCount} firma atlandı. Sitesi olanlarda e-posta aranıyor.";

            if (limitBlockedCount > 0)
                TempData["Error"] = $"{limitBlockedCount} firma paket limiti nedeniyle kaydedilemedi.";

            return View("Index", places);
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