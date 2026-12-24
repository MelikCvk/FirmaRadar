using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class AccountController : Controller
    {
        public const int MinPasswordLength = 8;
        public const int TrialDays = 14;
        private static readonly TimeSpan LoginWindow = TimeSpan.FromMinutes(15);

        // Kayıtlı olmayan e-postada da aynı süre harcanır; yanıt süresinden hesap varlığı anlaşılmaz
        private static readonly string DummyHash = PasswordHelper.Hash(Guid.NewGuid().ToString());

        private readonly AppDbContext _context;
        private readonly AuthService _auth;
        private readonly AttemptLimiter _limiter;
        private readonly AppPaths _paths;
        private readonly IConfiguration _configuration;

        public AccountController(AppDbContext context, AuthService auth, AttemptLimiter limiter, AppPaths paths, IConfiguration configuration)
        {
            _context = context;
            _auth = auth;
            _limiter = limiter;
            _paths = paths;
            _configuration = configuration;
        }

        private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "-";
        private bool RegistrationOpen => _configuration.GetValue("Site:KayitAcik", true);

        [HttpGet]
        public async Task<IActionResult> Login()
        {
            if (await DatabaseInitializer.NeedsSetupAsync(_context))
                return RedirectToAction("Setup");

            return LoginView();
        }

        private ViewResult LoginView(string? error = null)
        {
            ViewBag.Error = error;
            ViewBag.RegistrationOpen = RegistrationOpen;
            ViewBag.SupportEmail = _configuration["Site:DestekEposta"];
            return View("Login");
        }

        [HttpPost]
        public async Task<IActionResult> Login(string email, string password)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return LoginView("E-posta ve şifre zorunludur.");

            email = email.Trim().ToLowerInvariant();

            string pairKey = $"giris:{ClientIp}:{email}", ipKey = $"giris-ip:{ClientIp}", emailKey = $"giris-mail:{email}";

            if (_limiter.IsBlocked(pairKey, 5) || _limiter.IsBlocked(ipKey, 30) || _limiter.IsBlocked(emailKey, 30))
                return LoginView("Çok fazla hatalı deneme yapıldı. 15 dakika sonra tekrar deneyin.");

            var user = await _context.AppUsers.Include(x => x.Tenant).FirstOrDefaultAsync(x => x.Email == email);
            var passwordOk = PasswordHelper.Verify(password, user?.PasswordHash ?? DummyHash);

            if (user == null || !passwordOk)
            {
                _limiter.Hit(pairKey, LoginWindow);
                _limiter.Hit(ipKey, LoginWindow);
                _limiter.Hit(emailKey, LoginWindow);
                return LoginView("E-posta veya şifre hatalı.");
            }

            if (!AuthService.CanSignIn(user))
                return LoginView("Hesabınız kapalı. Bizimle iletişime geçin.");

            _limiter.Reset(pairKey);

            if (PasswordHelper.NeedsRehash(user.PasswordHash))
            {
                user.PasswordHash = PasswordHelper.Hash(password);
                await _context.SaveChangesAsync();
            }

            _auth.SignIn(HttpContext, user);

            return user.Role == "SuperAdmin"
                ? RedirectToAction("Index", "SuperAdmin")
                : RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register() => RegistrationOpen ? View() : RedirectToAction("Login");

        [HttpPost]
        public async Task<IActionResult> Register(string companyName, string fullName, string email, string password)
        {
            if (!RegistrationOpen)
                return RedirectToAction("Login");

            IActionResult Fail(string message)
            {
                ViewBag.Error = message;
                ViewBag.CompanyName = companyName;
                ViewBag.FullName = fullName;
                ViewBag.Email = email;
                return View("Register");
            }

            if (string.IsNullOrWhiteSpace(companyName) || string.IsNullOrWhiteSpace(fullName))
                return Fail("Tüm alanlar zorunludur.");

            if (companyName.Trim().Length > 200 || fullName.Trim().Length > 150)
                return Fail("Firma adı veya ad soyad çok uzun.");

            var error = ValidateCredentials(ref email, password);
            if (error != null)
                return Fail(error);

            var key = $"kayit:{ClientIp}";
            if (_limiter.IsBlocked(key, 5))
                return Fail("Kısa sürede çok fazla hesap açıldı. Bir saat sonra tekrar deneyin.");

            if (await _context.AppUsers.AnyAsync(x => x.Email == email))
                return Fail("Bu e-posta zaten kayıtlı.");

            var tenant = new Tenant { CompanyName = companyName.Trim(), PackageName = "Starter" };
            var planId = await _context.SubscriptionPlans.Where(x => x.PlanName == tenant.PackageName).Select(x => x.Id).FirstAsync();

            // Hepsi tek seferde kaydedilir; yarım hesap kalmaz
            _context.AppUsers.Add(new AppUser
            {
                Tenant = tenant,
                FullName = fullName.Trim(),
                Email = email,
                PasswordHash = PasswordHelper.Hash(password),
                Role = "Admin"
            });
            _context.TenantSubscriptions.Add(new TenantSubscription
            {
                Tenant = tenant,
                SubscriptionPlanId = planId,
                EndsAt = DateTime.Now.AddDays(TrialDays)
            });

            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateException) { return Fail("Bu e-posta zaten kayıtlı."); }

            _limiter.Hit(key, TimeSpan.FromHours(1));

            TempData["Success"] = "Hesabınız oluşturuldu. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        /// <summary>İlk yönetici hesabı. Kod yalnızca sunucudaki App_Data/kurulum-kodu.txt dosyasındadır.</summary>
        [HttpGet]
        public async Task<IActionResult> Setup() =>
            await DatabaseInitializer.NeedsSetupAsync(_context) ? View() : RedirectToAction("Login");

        [HttpPost]
        public async Task<IActionResult> Setup(string code, string fullName, string email, string password)
        {
            if (!await DatabaseInitializer.NeedsSetupAsync(_context))
                return RedirectToAction("Login");

            IActionResult Fail(string message)
            {
                ViewBag.Error = message;
                ViewBag.FullName = fullName;
                ViewBag.Email = email;
                return View("Setup");
            }

            var key = $"kurulum:{ClientIp}";
            if (_limiter.IsBlocked(key, 10))
                return Fail("Çok fazla hatalı deneme yapıldı. 15 dakika sonra tekrar deneyin.");

            var expected = System.IO.File.Exists(_paths.SetupCodeFile) ? (await System.IO.File.ReadAllTextAsync(_paths.SetupCodeFile)).Trim() : "";

            if (expected.Length == 0 || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes((code ?? "").Trim().ToUpperInvariant())))
            {
                _limiter.Hit(key, LoginWindow);
                return Fail("Kurulum kodu hatalı.");
            }

            if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 150)
                return Fail("Ad soyad zorunludur.");

            var error = ValidateCredentials(ref email, password);
            if (error != null)
                return Fail(error);

            var user = await _context.AppUsers.FirstOrDefaultAsync(x => x.Email == email);

            if (user != null && user.Role != "SuperAdmin")
                return Fail("Bu e-posta bir müşteri hesabında kullanılıyor.");

            if (user == null)
                _context.AppUsers.Add(user = new AppUser { Email = email, Role = "SuperAdmin" });

            user.FullName = fullName.Trim();
            user.PasswordHash = PasswordHelper.Hash(password);
            user.IsActive = true;
            await _context.SaveChangesAsync();

            System.IO.File.Delete(_paths.SetupCodeFile);

            TempData["Success"] = "Yönetici hesabı açıldı. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Password() => View();

        [HttpPost]
        public async Task<IActionResult> Password(string currentPassword, string newPassword)
        {
            var id = HttpContext.Session.GetInt32("UserId");
            var user = await _context.AppUsers.FirstAsync(x => x.Id == id);
            var key = $"sifre:{user.Id}";

            if (_limiter.IsBlocked(key, 5))
            {
                TempData["Error"] = "Çok fazla hatalı deneme yapıldı. 15 dakika sonra tekrar deneyin.";
                return RedirectToAction("Password");
            }

            if (!PasswordHelper.Verify(currentPassword ?? "", user.PasswordHash))
            {
                _limiter.Hit(key, LoginWindow);
                TempData["Error"] = "Mevcut şifre hatalı.";
                return RedirectToAction("Password");
            }

            var error = ValidatePassword(newPassword);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Password");
            }

            user.PasswordHash = PasswordHelper.Hash(newPassword);
            await _context.SaveChangesAsync();
            _auth.SignIn(HttpContext, user);

            TempData["Success"] = "Şifreniz değiştirildi.";
            return RedirectToAction("Password");
        }

        public IActionResult Expired()
        {
            ViewBag.SupportEmail = _configuration["Site:DestekEposta"];
            return View();
        }

        public IActionResult Logout()
        {
            _auth.SignOut(HttpContext);
            return RedirectToAction("Login");
        }

        private static string? ValidateCredentials(ref string email, string password)
        {
            email = (email ?? "").Trim().ToLowerInvariant();

            if (email.Length > 150 || !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                return "Geçerli bir e-posta adresi giriniz.";

            return ValidatePassword(password);
        }

        private static string? ValidatePassword(string? password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength)
                return $"Şifre en az {MinPasswordLength} karakter olmalıdır.";

            return password.ToLowerInvariant() is "admin123!" or "12345678" or "123456789" or "password" or "sifre123"
                ? "Bu şifre çok kolay tahmin edilir, başka bir şifre seçin."
                : null;
        }
    }
}
