using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SearchController : Controller
    {
        private readonly GooglePlacesService _googlePlacesService;
        private readonly AppDbContext _context;
        private readonly LimitService _limitService;

        public SearchController(GooglePlacesService googlePlacesService, AppDbContext context, LimitService limitService)
        {
            _googlePlacesService = googlePlacesService;
            _context = context;
            _limitService = limitService;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private void LoadSectorViewBag()
        {
            ViewBag.Sectors = _context.SectorOptions
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => x.Name)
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
            ViewBag.SelectAllSectors = false;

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
            bool selectAllSectors = false)
        {
            LoadSectorViewBag();
            SetSearchViewBags(country, countryPlaceId, city, selectedDistricts, neighborhood, selectedSectors, customSector, selectAllSectors);

            if (string.IsNullOrWhiteSpace(country) || string.IsNullOrWhiteSpace(countryPlaceId))
            {
                ViewBag.ApiError = "Lütfen ülke seçin.";
                return View(new List<PlaceResult>());
            }

            var sectorsToSearch = BuildSectorList(selectedSectors, customSector, selectAllSectors);

            if (!sectorsToSearch.Any())
            {
                ViewBag.ApiError = "Lütfen en az bir sektör seçin.";
                return View(new List<PlaceResult>());
            }

            var districtsToSearch = BuildDistrictList(selectedDistricts);

            try
            {
                var finalResults = new List<PlaceResult>();
                var seenPlaceIds = new HashSet<string>();

                foreach (var district in districtsToSearch)
                {
                    foreach (var sector in sectorsToSearch)
                    {
                        var results = await _googlePlacesService.SearchPlacesAsync(
                            country.Trim(),
                            city?.Trim(),
                            district?.Trim(),
                            neighborhood?.Trim(),
                            sector.Trim()
                        );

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

                if (!finalResults.Any())
                {
                    ViewBag.ApiError = "Bu konum ve sektörler için sonuç bulunamadı.";
                    return View(new List<PlaceResult>());
                }

                return View(finalResults);
            }
            catch (Exception ex)
            {
                ViewBag.ApiError = ex.Message;
                return View(new List<PlaceResult>());
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveSelected(
            List<PlaceResult> places,
            List<int>? selectedIndexes,
            string country,
            string countryPlaceId,
            string? city,
            List<string>? selectedDistricts,
            string? neighborhood,
            List<string>? selectedSectors,
            string? customSector,
            bool selectAllSectors,
            string saveMode)
        {
            LoadSectorViewBag();
            SetSearchViewBags(country, countryPlaceId, city, selectedDistricts, neighborhood, selectedSectors, customSector, selectAllSectors);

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

            foreach (var place in selectedPlaces)
            {
                if (string.IsNullOrWhiteSpace(place.PlaceId))
                {
                    skippedCount++;
                    continue;
                }

                var exists = _context.Leads.Any(x =>
                    x.GooglePlaceId == place.PlaceId &&
                    x.TenantId == tenantId);

                if (exists)
                {
                    skippedCount++;
                    continue;
                }

                if (!_limitService.CanAddLead(tenantId, role))
                {
                    limitBlockedCount++;
                    continue;
                }

                var lead = new Lead
                {
                    TenantId = IsSuperAdmin() ? null : tenantId,
                    CompanyName = place.CompanyName ?? "Firma adı bulunamadı",
                    Phone = place.Phone,
                    Website = place.Website,
                    Address = place.Address,
                    GooglePlaceId = place.PlaceId,
                    GoogleMapsUrl = place.GoogleMapsUrl,
                    Rating = place.Rating,
                    ReviewCount = place.ReviewCount,
                    City = city,
                    District = BuildDistrictText(place.SearchDistrict, neighborhood),
                    Sector = place.SearchSector ?? customSector,
                    Status = "Yeni",
                    CreatedAt = DateTime.Now
                };

                _context.Leads.Add(lead);
                _context.SaveChanges();

                savedCount++;
            }

            TempData["Success"] = $"{savedCount} firma kaydedildi. {skippedCount} firma atlandı.";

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

        private List<string> BuildSectorList(List<string>? selectedSectors, string? customSector, bool selectAllSectors)
        {
            var sectors = new List<string>();

            if (selectAllSectors)
            {
                sectors.AddRange(_context.SectorOptions
                    .Where(x => x.IsActive)
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.Name)
                    .Select(x => x.Name)
                    .ToList());
            }
            else if (selectedSectors != null)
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
            string? customSector,
            bool selectAllSectors)
        {
            ViewBag.Country = country;
            ViewBag.CountryPlaceId = countryPlaceId;
            ViewBag.City = city;
            ViewBag.SelectedDistricts = selectedDistricts ?? new List<string>();
            ViewBag.Neighborhood = neighborhood;
            ViewBag.SelectedSectors = selectedSectors ?? new List<string>();
            ViewBag.CustomSector = customSector;
            ViewBag.SelectAllSectors = selectAllSectors;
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