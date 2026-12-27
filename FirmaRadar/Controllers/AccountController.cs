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
        public static readonly TimeSpan LoginWindow = TimeSpan.FromMinutes(15);

        // Kayıtlı olmayan e-postada da aynı süre harcanır; yanıt süresinden hesap varlığı anlaşılmaz
        private static readonly string DummyHash = PasswordHelper.Hash(Guid.NewGuid().ToString());

        private readonly AppDbContext _context;
        private readonly AuthService _auth;
        private readonly AttemptLimiter _limiter;
        private readonly AppPaths _paths;
        private readonly SiteSettings _settings;
        private readonly AuditService _audit;
        private readonly SystemMailer _mailer;

        public AccountController(AppDbContext context, AuthService auth, AttemptLimiter limiter, AppPaths paths, SiteSettings settings, AuditService audit, SystemMailer mailer)
        {
            _context = context;
            _auth = auth;
            _limiter = limiter;
            _paths = paths;
            _settings = settings;
            _audit = audit;
            _mailer = mailer;
        }

        private string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "-";
        private bool RegistrationOpen => _settings.RegistrationOpen;

        [HttpGet]
        public async Task<IActionResult> Login()
        {
            if (await DatabaseInitializer.NeedsSetupAsync(_context))
                return RedirectToAction("Setup");

            return LoginView(TempData["Error"] as string);
        }

        private ViewResult LoginView(string? error = null)
        {
            ViewBag.Error = error;
            ViewBag.RegistrationOpen = RegistrationOpen;
            ViewBag.CanReset = _mailer.IsConfigured;
            ViewBag.SupportEmail = _settings.SupportEmail;
            return View("Login");
        }

        [HttpPost]
        public async Task<IActionResult> Login(string email, string password, [FromQuery] string? donus = null)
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

            if (Url.IsLocalUrl(donus))
                return LocalRedirect(donus!);

            return user.Role == "SuperAdmin"
                ? RedirectToAction("Index", "SuperAdmin")
                : RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register() => RegistrationOpen ? View() : RedirectToAction("Login");

        [HttpPost]
        public async Task<IActionResult> Register(string companyName, string fullName, string email, string password, bool terms)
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

            var error = ValidateNames(companyName, fullName, terms) ?? ValidateCredentials(ref email, password);
            if (error != null)
                return Fail(error);

            var key = $"kayit:{ClientIp}";
            if (_limiter.IsBlocked(key, 5))
                return Fail(TooManyRegistrations);

            if (await _context.AppUsers.AnyAsync(x => x.Email == email))
                return Fail("Bu e-posta zaten kayıtlı.");

            var tenant = (await NewCustomerAsync(_context, companyName, fullName, email, PasswordHelper.Hash(password), ClientIp)).Tenant!;

            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateException) { return Fail("Bu e-posta zaten kayıtlı."); }

            _limiter.Hit(key, TimeSpan.FromHours(1));
            await _audit.WriteAsync($"Yeni kayıt: {tenant.CompanyName}", email, tenant.Id);

            TempData["Success"] = "Hesabınız oluşturuldu. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        public const string TooManyRegistrations = "Kısa sürede çok fazla hesap açıldı. Bir saat sonra tekrar deneyin.";

        public static string? ValidateNames(string? companyName, string? fullName, bool terms)
        {
            if (string.IsNullOrWhiteSpace(companyName) || string.IsNullOrWhiteSpace(fullName))
                return "Tüm alanlar zorunludur.";

            if (companyName.Trim().Length > 200 || fullName.Trim().Length > 150)
                return "Firma adı veya ad soyad çok uzun.";

            return terms ? null : "Kayıt için kullanım şartlarını kabul edin.";
        }

        /// <summary>Deneme paketli yeni müşteri ve kullanıcısı. Çağıran tek seferde kaydeder; yarım hesap kalmaz.</summary>
        public static async Task<AppUser> NewCustomerAsync(AppDbContext context, string companyName, string fullName, string email, string passwordHash, string ip)
        {
            var tenant = new Tenant { CompanyName = companyName.Trim(), PackageName = SubscriptionPlan.Trial };
            var planId = await context.SubscriptionPlans.Where(x => x.PlanName == tenant.PackageName).Select(x => x.Id).FirstAsync();
            var user = new AppUser
            {
                Tenant = tenant,
                FullName = fullName.Trim(),
                Email = email,
                PasswordHash = passwordHash,
                Role = "Admin",
                TermsAcceptedAt = DateTime.Now,
                TermsIpAddress = ip
            };

            context.AppUsers.Add(user);
            context.TenantSubscriptions.Add(new TenantSubscription { Tenant = tenant, SubscriptionPlanId = planId, EndsAt = DateTime.Now.AddDays(TrialDays) });
            return user;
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
        public async Task<IActionResult> Password()
        {
            var id = HttpContext.Session.GetInt32("UserId");
            ViewBag.HasPassword = PasswordHelper.HasPassword(await _context.AppUsers.Where(x => x.Id == id).Select(x => x.PasswordHash).FirstAsync());
            return View();
        }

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

            if (PasswordHelper.HasPassword(user.PasswordHash) && !PasswordHelper.Verify(currentPassword ?? "", user.PasswordHash))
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

        [HttpGet]
        public IActionResult Forgot() => _mailer.IsConfigured ? View() : RedirectToAction("Login");

        [HttpPost]
        public async Task<IActionResult> Forgot(string email, [FromServices] UnsubscribeLinks links)
        {
            if (!_mailer.IsConfigured)
                return RedirectToAction("Login");

            email = (email ?? "").Trim().ToLowerInvariant();
            string ipKey = $"sifirla-ip:{ClientIp}", mailKey = $"sifirla:{email}";

            if (!_limiter.IsBlocked(ipKey, 10) && !_limiter.IsBlocked(mailKey, 3))
            {
                _limiter.Hit(ipKey, TimeSpan.FromHours(1));
                _limiter.Hit(mailKey, TimeSpan.FromHours(1));

                var user = await _context.AppUsers.Include(x => x.Tenant).FirstOrDefaultAsync(x => x.Email == email);

                if (user != null && AuthService.CanSignIn(user))
                {
                    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                    _context.PasswordResetTokens.Add(new PasswordResetToken { AppUserId = user.Id, TokenHash = TokenHash(token), ExpiresAt = DateTime.Now.AddHours(1) });
                    await _context.SaveChangesAsync();

                    _mailer.Queue(email, _settings["MarkaAdi"] + " şifre sıfırlama",
                        $"Merhaba {user.FullName},\n\nYeni şifre belirlemek için bağlantıyı açın (1 saat geçerlidir):\n{links.SiteUrl(Request)}/sifre-yenile?t={token}\n\nBu isteği siz yapmadıysanız bu maili dikkate almayın.");
                }
            }

            // Hesap olsa da olmasa da aynı yanıt
            TempData["Success"] = "Bu e-posta kayıtlıysa şifre sıfırlama bağlantısı gönderildi. Gelen kutunuzu ve istenmeyen klasörünü kontrol edin.";
            return RedirectToAction("Login");
        }

        private static string TokenHash(string? token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? "")));

        private Task<PasswordResetToken?> FindTokenAsync(string? token)
        {
            var hash = TokenHash(token);
            var now = DateTime.Now;
            return _context.PasswordResetTokens.Include(x => x.AppUser).FirstOrDefaultAsync(x => x.TokenHash == hash && x.UsedAt == null && x.ExpiresAt > now);
        }

        [HttpGet]
        public async Task<IActionResult> Reset(string? t)
        {
            ViewBag.Token = t;
            ViewBag.Valid = await FindTokenAsync(t) != null;
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Reset(string? t, string password)
        {
            var row = await FindTokenAsync(t);
            ViewBag.Token = t;
            ViewBag.Valid = row != null;

            if (row == null)
                return View();

            if (ValidatePassword(password) is { } error)
            {
                ViewBag.Error = error;
                return View();
            }

            row.UsedAt = DateTime.Now;
            row.AppUser!.PasswordHash = PasswordHelper.Hash(password);
            await _context.SaveChangesAsync();
            await _context.PasswordResetTokens.Where(x => x.AppUserId == row.AppUserId && x.UsedAt == null).ExecuteDeleteAsync();
            await _audit.WriteAsync("Şifre e-posta bağlantısıyla sıfırlandı.", row.AppUser.Email, row.AppUser.TenantId);

            TempData["Success"] = "Şifreniz değişti. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        public IActionResult Expired()
        {
            ViewBag.CanBuy = _settings.SatisAcik;
            ViewBag.SupportEmail = _settings.SupportEmail;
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
