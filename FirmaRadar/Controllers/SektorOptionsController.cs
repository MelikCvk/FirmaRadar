using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SectorOptionsController : Controller
    {
        private readonly AppDbContext _context;

        public SectorOptionsController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            var sectors = _context.SectorOptions
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .ToList();

            return View(sectors);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new SectorOption
            {
                IsActive = true,
                SortOrder = 0
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(SectorOption sector)
        {
            if (!ModelState.IsValid)
                return View(sector);

            var exists = _context.SectorOptions
                .Any(x => x.Name == sector.Name);

            if (exists)
            {
                TempData["Error"] = "Bu sektör zaten kayıtlı.";
                return View(sector);
            }

            _context.SectorOptions.Add(sector);
            _context.SaveChanges();

            TempData["Success"] = "Sektör başarıyla eklendi.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var sector = _context.SectorOptions.FirstOrDefault(x => x.Id == id);

            if (sector == null)
            {
                TempData["Error"] = "Sektör bulunamadı.";
                return RedirectToAction("Index");
            }

            return View(sector);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(SectorOption sector)
        {
            if (!ModelState.IsValid)
                return View(sector);

            var existing = _context.SectorOptions.FirstOrDefault(x => x.Id == sector.Id);

            if (existing == null)
            {
                TempData["Error"] = "Sektör bulunamadı.";
                return RedirectToAction("Index");
            }

            var duplicate = _context.SectorOptions
                .Any(x => x.Id != sector.Id && x.Name == sector.Name);

            if (duplicate)
            {
                TempData["Error"] = "Bu sektör adı başka bir kayıtta kullanılıyor.";
                return View(sector);
            }

            existing.Name = sector.Name;
            existing.Category = sector.Category?.Trim();
            existing.IsActive = sector.IsActive;
            existing.SortOrder = sector.SortOrder;

            _context.SaveChanges();

            TempData["Success"] = "Sektör güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleActive(int id)
        {
            var sector = _context.SectorOptions.FirstOrDefault(x => x.Id == id);

            if (sector == null)
            {
                TempData["Error"] = "Sektör bulunamadı.";
                return RedirectToAction("Index");
            }

            sector.IsActive = !sector.IsActive;
            _context.SaveChanges();

            TempData["Success"] = sector.IsActive
                ? "Sektör aktif edildi."
                : "Sektör pasife alındı.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var sector = _context.SectorOptions.FirstOrDefault(x => x.Id == id);

            if (sector == null)
            {
                TempData["Error"] = "Sektör bulunamadı.";
                return RedirectToAction("Index");
            }

            _context.SectorOptions.Remove(sector);
            _context.SaveChanges();

            TempData["Success"] = "Sektör silindi.";
            return RedirectToAction("Index");
        }
    }
}