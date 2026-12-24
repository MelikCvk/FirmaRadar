using System.Text.RegularExpressions;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class LandingController(AppDbContext db, SiteSettings settings, AuthService auth, AttemptLimiter limiter, SystemMailer mailer) : Controller
    {
        public async Task<IActionResult> Index()
        {
            if (!Request.Query.ContainsKey("onizle") && await auth.GetUserAsync(HttpContext) != null)
                return RedirectToAction("Index", "Home");

            if (await DatabaseInitializer.NeedsSetupAsync(db))
                return RedirectToAction("Setup", "Account");

            ViewBag.SectorCount = await db.SectorOptions.CountAsync(x => x.IsActive);
            return View(await PlansAsync());
        }

        private Task<List<SubscriptionPlan>> PlansAsync() => db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.IsVisible || x.PlanName == SubscriptionPlan.Trial).OrderBy(x => x.SortOrder).ThenBy(x => x.MonthlyPrice).ToListAsync();

        [HttpGet]
        public IActionResult Contact() => View();

        [HttpGet]
        public IActionResult Topic(string id) => Konular.Liste.FirstOrDefault(x => x.Adres == id) is { } konu ? View(konu) : NotFound();

        [HttpPost]
        public async Task<IActionResult> Demo(string fullName, string companyName, string email, string phone, string? note, string? website, bool contact = false)
        {
            var back = contact ? "/iletisim#demo" : "/#demo";

            // "website" kutusu ziyaretçiye görünmez; doldurulduysa gönderen bottur
            if (!string.IsNullOrEmpty(website))
                return Done(back);

            var key = $"demo:{HttpContext.Connection.RemoteIpAddress}";

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone) || !Regex.IsMatch(email ?? "", @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                TempData["Error"] = "Ad soyad, telefon ve geçerli bir e-posta yazın.";
                return Redirect(back);
            }

            if (limiter.IsBlocked(key, 5))
            {
                TempData["Error"] = "Kısa sürede çok fazla talep gönderildi. Bir saat sonra tekrar deneyin.";
                return Redirect(back);
            }

            limiter.Hit(key, TimeSpan.FromHours(1));

            var request = new DemoRequest
            {
                FullName = Text.Cut(fullName.Trim(), 150)!, CompanyName = Text.Cut(companyName?.Trim(), 200) ?? "",
                Email = Text.Cut(email!.Trim(), 150)!, Phone = Text.Cut(phone.Trim(), 50)!, Note = Text.Cut(note?.Trim(), 1000)
            };
            db.DemoRequests.Add(request);
            await db.SaveChangesAsync();

            if (settings.SupportEmail != "")
                mailer.Queue(settings.SupportEmail, "Yeni demo talebi",
                    $"{request.FullName}\n{request.CompanyName}\n{request.Email}\n{request.Phone}\n\n{request.Note}");

            return Done(back);
        }

        private IActionResult Done(string back)
        {
            TempData["Success"] = "Talebiniz bize ulaştı. En kısa sürede sizi arayacağız.";
            return Redirect(back);
        }
    }
}
