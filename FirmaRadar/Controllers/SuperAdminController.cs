using System.Globalization;
using System.Security.Cryptography;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    // Yetki RequireLoginFilter'da: bu denetleyiciye yalnızca SuperAdmin girebilir
    public class SuperAdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly AuditService _audit;

        public SuperAdminController(AppDbContext context, AuditService audit)
        {
            _context = context;
            _audit = audit;
        }

        public IActionResult Index()
        {
            ViewBag.TotalTenants = _context.Tenants.Count();
            ViewBag.TotalUsers = _context.AppUsers.Count();
            ViewBag.TotalLeads = _context.Leads.Count();
            ViewBag.TotalSms = _context.SmsLogs.Count();
            ViewBag.TotalEmails = _context.EmailLogs.Count();

            ViewBag.Plans = _context.SubscriptionPlans.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.MonthlyPrice).ToList();
            ViewBag.Users = _context.AppUsers.AsNoTracking().Where(x => x.TenantId != null).ToList().ToLookup(x => x.TenantId!.Value);
            ViewBag.LeadCounts = _context.Leads.Where(x => x.TenantId != null).GroupBy(x => x.TenantId!.Value)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionary(x => x.Key, x => x.Count);

            ViewBag.Transfers = _context.PaymentOrders.AsNoTracking().Include(x => x.Tenant)
                .Where(x => x.Method == PaymentOrder.Transfer && (x.Status == PaymentOrder.Reported || x.Status == PaymentOrder.Pending))
                .OrderBy(x => x.Status == PaymentOrder.Reported ? 0 : 1).ThenByDescending(x => x.Id).Take(50).ToList();
            ViewBag.NewDemos = _context.DemoRequests.Count(x => !x.IsHandled);

            // Süresi olmayan (null) kayıt en geç bitendir
            ViewBag.Ends = _context.TenantSubscriptions.AsNoTracking().Where(x => x.IsActive).ToList()
                .GroupBy(x => x.TenantId)
                .ToDictionary(g => g.Key, g => g.Any(x => x.EndsAt == null) ? null : g.Max(x => x.EndsAt));

            return View(_context.Tenants.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToList());
        }

        [HttpPost]
        public async Task<IActionResult> UpdateTenant(int id, string packageName, string? endsAt, bool isActive, string? companyName = null)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(x => x.Id == id);
            var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(x => x.PlanName == packageName);

            if (tenant == null || plan == null)
            {
                TempData["Error"] = "Müşteri veya paket bulunamadı.";
                return RedirectToAction("Index");
            }

            DateTime? end = null;
            if (!string.IsNullOrWhiteSpace(endsAt))
            {
                if (!DateTime.TryParseExact(endsAt, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    TempData["Error"] = "Bitiş tarihi geçersiz.";
                    return RedirectToAction("Index");
                }
                // Seçilen gün dahil
                end = day.AddDays(1).AddSeconds(-1);
            }

            companyName = companyName?.Trim();
            if (companyName?.Length > 200)
            {
                TempData["Error"] = "Firma adı en fazla 200 karakter olabilir.";
                return RedirectToAction("Index");
            }

            if (!string.IsNullOrEmpty(companyName)) tenant.CompanyName = companyName;
            tenant.PackageName = plan.PlanName;
            tenant.IsActive = isActive;

            var active = await _context.TenantSubscriptions.Where(x => x.TenantId == id && x.IsActive).ToListAsync();

            if (active.Count != 1 || active[0].SubscriptionPlanId != plan.Id || active[0].EndsAt?.Date != end?.Date)
            {
                active.ForEach(x => x.IsActive = false);
                _context.TenantSubscriptions.Add(new TenantSubscription { TenantId = id, SubscriptionPlanId = plan.Id, EndsAt = end });
            }

            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{tenant.CompanyName}: paket {plan.PlanName}, bitiş {end?.ToString("dd.MM.yyyy") ?? "süresiz"}, {(isActive ? "aktif" : "kapalı")}");
            TempData["Success"] = $"{tenant.CompanyName} güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ToggleTenant(int id)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(x => x.Id == id);

            if (tenant == null)
            {
                TempData["Error"] = "Müşteri bulunamadı.";
                return RedirectToAction("Index");
            }

            tenant.IsActive = !tenant.IsActive;
            await _context.SaveChangesAsync();

            var result = $"{tenant.CompanyName} {(tenant.IsActive ? "açıldı" : "kapatıldı")}";
            await _audit.WriteAsync(result);
            TempData["Success"] = result + ".";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateUser(int userId, string fullName, string email, bool isActive)
        {
            var user = await _context.AppUsers.FirstOrDefaultAsync(x => x.Id == userId && x.TenantId != null);
            fullName = (fullName ?? "").Trim();
            email = (email ?? "").Trim().ToLowerInvariant();

            string? error = user == null ? "Kullanıcı bulunamadı."
                : fullName.Length is 0 or > 150 ? "Ad soyad 1-150 karakter olmalı."
                : email.Length > 150 || !System.Net.Mail.MailAddress.TryCreate(email, out _) ? "E-posta adresi geçersiz."
                : await _context.AppUsers.AnyAsync(x => x.Id != userId && x.Email == email) ? "Bu e-posta başka bir hesapta kullanılıyor."
                : null;

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Index");
            }

            // E-posta değişince hesap başka kişiye geçmiş olabilir; eski Google bağı kopar
            if (user!.Email != email) user.GoogleId = null;
            user.FullName = fullName;
            user.Email = email;
            user.IsActive = isActive;
            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{email} kullanıcısı güncellendi, {(isActive ? "aktif" : "kapalı")}");
            TempData["Success"] = $"{email} güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdatePlan(int id, int leadLimit, int searchLimit, int mailLimit, int smsLimit, string monthlyPrice, bool? isVisible = null, bool? isPopular = null, string? badge = null, int? sortOrder = null)
        {
            var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(x => x.Id == id);

            if (plan == null || !ModelState.IsValid || leadLimit < 0 || searchLimit < 0 || mailLimit < 0 || smsLimit < 0 ||
                !decimal.TryParse((monthlyPrice ?? "").Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price) ||
                price > 1_000_000)
            {
                TempData["Error"] = "Paket kaydedilemedi: sayıları kontrol edin.";
                return RedirectToAction("Index");
            }

            plan.LeadLimit = leadLimit;
            plan.SearchLimit = searchLimit;
            plan.MailLimit = mailLimit;
            plan.SmsLimit = smsLimit;
            plan.MonthlyPrice = price;
            if (isVisible.HasValue)
            {
                plan.IsVisible = isVisible.Value;
                plan.IsPopular = isPopular == true;
                plan.Badge = Text.Cut(badge?.Trim(), 40);
                plan.SortOrder = sortOrder ?? 0;
            }
            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{plan.PlanName} paketi güncellendi, fiyat {price:0.00} TL");
            TempData["Success"] = $"{plan.PlanName} paketi güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(int userId)
        {
            var user = await _context.AppUsers.FirstOrDefaultAsync(x => x.Id == userId && x.TenantId != null);

            if (user == null)
            {
                TempData["Error"] = "Kullanıcı bulunamadı.";
                return RedirectToAction("Index");
            }

            var password = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 12);
            user.PasswordHash = PasswordHelper.Hash(password);
            await _context.SaveChangesAsync();

            await _audit.WriteAsync($"{user.Email} için geçici şifre oluşturuldu");
            TempData["Success"] = $"{user.Email} için geçici şifre: {password} (yalnızca şimdi görünür; müşteri girişten sonra değiştirmeli).";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult Settings([FromServices] SiteSettings settings, [FromServices] UnsubscribeLinks links)
        {
            ViewBag.GoogleReturnUrl = links.SiteUrl(Request) + GoogleGirisi.DonusYolu;
            ViewBag.CallbackUrl = $"{Request.Scheme}://{Request.Host}/odeme/bildirim";
            return View(settings);
        }

        [HttpPost]
        public async Task<IActionResult> Settings([FromServices] SiteSettings settings, IFormCollection form)
        {
            var googleId = form["GoogleGirisId"].ToString().Trim();
            if (googleId != "" && !googleId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal))
            {
                TempData["Error"] = "Google Client ID “.apps.googleusercontent.com” ile bitmeli. Hiçbir ayar değiştirilmedi.";
                return RedirectToAction("Settings");
            }

            var iban = new string(form["HavaleIban"].ToString().Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
            if (iban != "" && !IbanGecerli(iban))
            {
                TempData["Error"] = "IBAN hatalı: TR ile başlayan 26 karakter olmalı. Hiçbir ayar değiştirilmedi.";
                return RedirectToAction("Settings");
            }

            await settings.SaveAsync(_context, form.ToDictionary(x => x.Key, x => x.Value.ToString()));
            await _audit.WriteAsync("Site ayarları güncellendi");
            TempData["Success"] = "Ayarlar kaydedildi.";
            return RedirectToAction("Settings");
        }

        private static bool IbanGecerli(string iban)
        {
            if (iban.Length != 26 || !iban.StartsWith("TR") || !iban.Skip(2).All(char.IsAsciiDigit)) return false;
            // T=29, R=27; ilk dört karakter sona alınır, 97'ye bölümünden kalan 1 olmalı
            return iban[4..].Concat("2927").Concat(iban[2..4]).Aggregate(0, (k, c) => (k * 10 + (c - '0')) % 97) == 1;
        }

        /// <summary>Havaleyi onaylar: paket açılır ya da uzar.</summary>
        [HttpPost]
        public async Task<IActionResult> ApproveTransfer(int id, [FromServices] PaytrService payments)
        {
            var order = await _context.PaymentOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Method == PaymentOrder.Transfer && x.Status != PaymentOrder.Paid);

            if (order == null)
                TempData["Error"] = "Sipariş bulunamadı ya da zaten onaylanmış.";
            else
            {
                await payments.CompleteAsync(order.OrderNo, (long)Math.Round(order.Amount * 100));
                await _audit.WriteAsync($"Havale onaylandı: {order.OrderNo}, {order.PlanName}, {order.Amount:0.00} TL");
                TempData["Success"] = $"{order.OrderNo} onaylandı, {order.PlanName} paketi açıldı.";
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> RejectTransfer(int id)
        {
            var changed = await _context.PaymentOrders.Where(x => x.Id == id && x.Method == PaymentOrder.Transfer && x.Status != PaymentOrder.Paid)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, PaymentOrder.Failed).SetProperty(x => x.Error, "Ödeme hesabımızda görünmedi."));
            if (changed > 0) await _audit.WriteAsync($"Havale siparişi kapatıldı (#{id})");
            TempData[changed > 0 ? "Success" : "Error"] = changed > 0 ? "Sipariş kapatıldı." : "Sipariş bulunamadı.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult Brand() => View();

        [HttpPost]
        [RequestSizeLimit(40_000_000)]
        public async Task<IActionResult> Brand([FromServices] SiteSettings settings, [FromServices] Marka brand, [FromServices] IWebHostEnvironment env, IFormCollection form)
        {
            var color = form["Renk"].ToString();
            string? error = string.IsNullOrWhiteSpace(form["MarkaAdi"]) ? "Ürün adı boş olamaz."
                : !System.Text.RegularExpressions.Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$") ? "Renk geçersiz."
                : Marka.BeyazKarsitlik(color) < 3 ? "Bu renk çok açık; üstündeki beyaz yazı okunmuyor. Daha koyu bir ton seçin."
                : await brand.GorselleriKaydetAsync(form.Files);

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Brand");
            }

            await settings.SaveAsync(_context, form.ToDictionary(x => x.Key, x => x.Value.ToString()), "marka");
            brand.GuncellemeSayfasiniYaz(env.WebRootPath);
            await _audit.WriteAsync("Marka ayarları güncellendi");
            TempData["Success"] = "Marka kaydedildi; bütün ekranlarda geçerli.";
            return RedirectToAction("Brand");
        }

        [HttpPost]
        public async Task<IActionResult> ResetBrand([FromServices] Marka brand, [FromServices] IWebHostEnvironment env)
        {
            brand.Sifirla();
            brand.GuncellemeSayfasiniYaz(env.WebRootPath);
            await _audit.WriteAsync("Logo varsayılana döndürüldü");
            TempData["Success"] = "Varsayılan logoya dönüldü.";
            return RedirectToAction("Brand");
        }

        /// <summary>Yayın sırasında ziyaretçinin göreceği sayfa.</summary>
        public IActionResult UpdatePreview([FromServices] Marka brand, [FromServices] IWebHostEnvironment env) =>
            Content(brand.GuncellemeSayfasi(env.WebRootPath).Replace("<meta http-equiv=\"refresh\" content=\"10\">", ""), "text/html; charset=utf-8");

        [HttpGet]
        public IActionResult ContentPage([FromServices] SiteSettings settings) => View(settings);

        [HttpPost]
        public async Task<IActionResult> ContentPage([FromServices] SiteSettings settings, IFormCollection form)
        {
            await settings.SaveAsync(_context, form.ToDictionary(x => x.Key, x => x.Value.ToString()), "icerik");
            await _audit.WriteAsync("Site içeriği güncellendi");
            TempData["Success"] = "Site içeriği kaydedildi.";
            return RedirectToAction("ContentPage");
        }

        [HttpPost]
        public async Task<IActionResult> TestMail([FromServices] SiteSettings settings, [FromServices] EmailService email)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var to = await _context.AppUsers.Where(x => x.Id == userId).Select(x => x.Email).FirstAsync();

            if (settings.SystemMail is not { } mail)
                TempData["Error"] = "Önce SMTP bilgilerini kaydedin.";
            else
            {
                try
                {
                    await email.SendAsync(mail, EmailService.BuildSystemMessage(mail, to, settings["MarkaAdi"] + " deneme maili", "Sistem maili çalışıyor."));
                    TempData["Success"] = $"Deneme maili {to} adresine gönderildi.";
                }
                catch (Exception ex) { TempData["Error"] = "Mail gönderilemedi: " + Text.Cut(ex.Message, 300); }
            }

            return RedirectToAction("Settings");
        }

        public async Task<IActionResult> Kampanya([FromServices] KuponServisi kuponlar, [FromServices] KampanyaDuyurusu kampanya)
        {
            ViewBag.Kuponlar = await kuponlar.ListeAsync();
            ViewBag.Kampanya = await kampanya.OkuAsync();
            ViewBag.Durum = await kampanya.DurumAsync();
            ViewBag.Plans = await _context.SubscriptionPlans.AsNoTracking().Where(x => x.MonthlyPrice > 0 && x.PlanName != SubscriptionPlan.Trial).OrderBy(x => x.SortOrder).ToListAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> KuponEkle(string? kod, string? tur, string? deger, int? planId, string? sonGun, string? sinir, [FromServices] KuponServisi kuponlar)
        {
            if (await kuponlar.EkleAsync(kod, tur, deger, planId, sonGun, sinir) is { } hata)
                TempData["Error"] = hata;
            else
            {
                TempData["Success"] = $"{KuponServisi.Temizle(kod)} kodu eklendi. Müşteriler Paketim'de bu kodu girerek indirim alır.";
                await _audit.WriteAsync($"İndirim kodu eklendi: {KuponServisi.Temizle(kod)}");
            }
            return Redirect("/yonetim/kampanya#kuponlar");
        }

        [HttpPost]
        public async Task<IActionResult> KuponDurum(int id, bool aktif, [FromServices] KuponServisi kuponlar)
        {
            await kuponlar.AktifAsync(id, aktif);
            TempData["Success"] = aktif ? "Kod yeniden açıldı." : "Kod durduruldu; artık kullanılamaz.";
            return Redirect("/yonetim/kampanya#kuponlar");
        }

        [HttpPost]
        public async Task<IActionResult> KampanyaKaydet(bool acik, string[]? bicim, string? yer, string? baslik, string? metin, string? kod, string? dugme, string? adres, [FromServices] KampanyaDuyurusu kampanya)
        {
            if (await kampanya.KaydetAsync(acik, bicim, yer, baslik, metin, kod, dugme, adres) is { } hata)
                TempData["KampanyaHata"] = hata;
            else
                TempData["KampanyaMesaj"] = acik ? "Kaydedildi. Görmek için “Sitede gör”e dokunun." : "Kaydedildi; duyuru kapalı.";
            return Redirect("/yonetim/kampanya#kampanya");
        }

        public IActionResult Demos() => View(_context.DemoRequests.AsNoTracking().OrderBy(x => x.IsHandled).ThenByDescending(x => x.Id).Take(200).ToList());

        [HttpPost]
        public async Task<IActionResult> DemoHandled(int id)
        {
            await _context.DemoRequests.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsHandled, true));
            return RedirectToAction("Demos");
        }

        public IActionResult Logs()
        {
            ViewBag.Tenants = _context.Tenants.AsNoTracking().ToDictionary(x => x.Id, x => x.CompanyName);
            ViewBag.Errors = _context.ErrorLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(50).ToList();
            ViewBag.Orders = _context.PaymentOrders.AsNoTracking().OrderByDescending(x => x.Id).Take(50).ToList();
            return View(_context.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(200).ToList());
        }
    }
}
