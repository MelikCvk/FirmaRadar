using System.Security.Cryptography;
using System.Text;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    /// <summary>Google ile giriş, kayıt ve var olan hesaba ilk bağlama.</summary>
    public class GoogleController(AppDbContext context, AuthService auth, AttemptLimiter limiter, SiteSettings settings,
        AuditService audit, GoogleGirisi google, UnsubscribeLinks links) : Controller
    {
        private const string DurumCerezi = "fr_google", BekleyenCerezi = "fr_google_kisi";

        private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "-";

        [HttpGet]
        public IActionResult Start(string? donus)
        {
            if (!google.Hazir)
                return RedirectToAction("Login", "Account");

            var durum = new GoogleGirisi.Durum(GoogleGirisi.Rastgele(), GoogleGirisi.Rastgele(), Url.IsLocalUrl(donus) ? donus : null);
            CerezYaz(DurumCerezi, google.Koru(durum));
            return Redirect(google.YetkiAdresi(links.SiteUrl(Request), durum));
        }

        [HttpGet]
        public async Task<IActionResult> Callback(string? code, string? state, string? error, CancellationToken iptal)
        {
            var durum = google.Coz<GoogleGirisi.Durum>(Request.Cookies[DurumCerezi]);
            Response.Cookies.Delete(DurumCerezi);

            if (!google.Hazir || error == "access_denied")
                return RedirectToAction("Login", "Account"); // kişi Google ekranında vazgeçti

            if (durum == null || string.IsNullOrEmpty(code) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(state ?? ""), Encoding.UTF8.GetBytes(durum.Kod))
                || await google.KimlikAlAsync(code, links.SiteUrl(Request), durum.Nonce, iptal) is not { } kisi)
                return Hata("Google ile giriş tamamlanamadı. Lütfen tekrar deneyin.");

            var user = await context.AppUsers.Include(x => x.Tenant).FirstOrDefaultAsync(x => x.GoogleId == kisi.Id, iptal);

            if (user != null)
                return Gir(user, durum.Donus);

            CerezYaz(BekleyenCerezi, google.Koru(new GoogleGirisi.Bekleyen(kisi, durum.Donus)));

            if (await context.AppUsers.AnyAsync(x => x.Email == kisi.Eposta, iptal))
                return RedirectToAction("Link");

            return settings.RegistrationOpen
                ? RedirectToAction("Register")
                : Hata("Bu Google hesabıyla kayıtlı üyelik yok. E-posta ve şifrenizle giriş yapın.");
        }

        private GoogleGirisi.Bekleyen? Bekleyen()
        {
            var b = google.Hazir ? google.Coz<GoogleGirisi.Bekleyen>(Request.Cookies[BekleyenCerezi]) : null;
            ViewBag.Email = b?.Kisi.Eposta;
            return b;
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (!settings.RegistrationOpen || Bekleyen() is not { } b)
                return RedirectToAction("Login", "Account");

            ViewBag.FullName = b.Kisi.Ad;
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(string companyName, string fullName, bool terms)
        {
            if (!settings.RegistrationOpen || Bekleyen() is not { } b)
                return RedirectToAction("Login", "Account");

            IActionResult Fail(string message)
            {
                ViewBag.Error = message;
                ViewBag.CompanyName = companyName;
                ViewBag.FullName = fullName;
                return View();
            }

            if (AccountController.ValidateNames(companyName, fullName, terms) is { } error)
                return Fail(error);

            var key = $"kayit:{ClientIp}";
            if (limiter.IsBlocked(key, 5))
                return Fail(AccountController.TooManyRegistrations);

            var user = await AccountController.NewCustomerAsync(context, companyName, fullName, b.Kisi.Eposta, PasswordHelper.NoPassword(), ClientIp);
            user.GoogleId = b.Kisi.Id;

            try { await context.SaveChangesAsync(); }
            catch (DbUpdateException) { return Hata("Bu e-posta zaten kayıtlı. Giriş yapın."); }

            limiter.Hit(key, TimeSpan.FromHours(1));
            await audit.WriteAsync($"Google ile yeni kayıt: {user.Tenant!.CompanyName}", user.Email, user.TenantId);

            Response.Cookies.Delete(BekleyenCerezi);
            return Gir(user, b.Donus);
        }

        /// <summary>
        /// Kayıtta e-posta doğrulanmadığı için, aynı adresle açılmış hesabı kimin açtığı bilinmez.
        /// Google ilk kez bağlanırken bu yüzden bir defa şifre istenir.
        /// </summary>
        [HttpGet]
        public IActionResult Link()
        {
            ViewBag.CanReset = HttpContext.RequestServices.GetRequiredService<SystemMailer>().IsConfigured;
            return Bekleyen() is null ? RedirectToAction("Login", "Account") : View();
        }

        [HttpPost]
        public async Task<IActionResult> Link(string password)
        {
            if (Bekleyen() is not { } b)
                return RedirectToAction("Login", "Account");

            ViewBag.CanReset = HttpContext.RequestServices.GetRequiredService<SystemMailer>().IsConfigured;
            string pairKey = $"giris:{ClientIp}:{b.Kisi.Eposta}", ipKey = $"giris-ip:{ClientIp}", emailKey = $"giris-mail:{b.Kisi.Eposta}";

            if (limiter.IsBlocked(pairKey, 5) || limiter.IsBlocked(ipKey, 30) || limiter.IsBlocked(emailKey, 30))
            {
                ViewBag.Error = "Çok fazla hatalı deneme yapıldı. 15 dakika sonra tekrar deneyin.";
                return View();
            }

            var user = await context.AppUsers.Include(x => x.Tenant).FirstOrDefaultAsync(x => x.Email == b.Kisi.Eposta);

            if (user == null || !PasswordHelper.Verify(password ?? "", user.PasswordHash))
            {
                foreach (var k in new[] { pairKey, ipKey, emailKey }) limiter.Hit(k, AccountController.LoginWindow);
                ViewBag.Error = "Şifre hatalı.";
                return View();
            }

            limiter.Reset(pairKey);

            if (AuthService.CanSignIn(user))
            {
                user.GoogleId = b.Kisi.Id;
                await context.SaveChangesAsync();
                await audit.WriteAsync("Google hesabı bağlandı.", user.Email, user.TenantId);
            }

            Response.Cookies.Delete(BekleyenCerezi);
            return Gir(user, b.Donus);
        }

        private IActionResult Gir(AppUser user, string? donus)
        {
            if (!AuthService.CanSignIn(user))
                return Hata("Hesabınız kapalı. Bizimle iletişime geçin.");

            auth.SignIn(HttpContext, user);

            if (Url.IsLocalUrl(donus))
                return LocalRedirect(donus!);

            return user.Role == "SuperAdmin" ? RedirectToAction("Index", "SuperAdmin") : RedirectToAction("Index", "Home");
        }

        private IActionResult Hata(string mesaj)
        {
            Response.Cookies.Delete(BekleyenCerezi);
            TempData["Error"] = mesaj;
            return RedirectToAction("Login", "Account");
        }

        private void CerezYaz(string ad, string deger) => Response.Cookies.Append(ad, deger, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            MaxAge = TimeSpan.FromMinutes(15)
        });
    }
}
