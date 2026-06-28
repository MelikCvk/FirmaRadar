using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace FirmaRadar.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;

        public AccountController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult Login()
        {
            HttpContext.Session.Clear();
            return View();
        }

        [HttpPost]
        public IActionResult Login(string email, string password)
        {
            HttpContext.Session.Clear();

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "E-posta ve şifre zorunludur.";
                return View();
            }

            email = email.Trim().ToLowerInvariant();

            var user = _context.AppUsers
                .FirstOrDefault(x => x.Email == email && x.IsActive);

            if (user == null)
            {
                ViewBag.Error = "Kullanıcı bulunamadı.";
                return View();
            }

            if (!PasswordHelper.Verify(password, user.PasswordHash))
            {
                ViewBag.Error = "Şifre hatalı.";
                return View();
            }

            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("FullName", user.FullName);
            HttpContext.Session.SetString("Role", user.Role);

            if (user.TenantId.HasValue)
                HttpContext.Session.SetInt32("TenantId", user.TenantId.Value);

            return user.Role == "SuperAdmin"
                ? RedirectToAction("Index", "SuperAdmin")
                : RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        public IActionResult Register(string companyName, string fullName, string email, string password)
        {
            // Validasyon
            if (string.IsNullOrWhiteSpace(companyName) ||
                string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Tüm alanlar zorunludur.";
                return View();
            }

            email = email.Trim().ToLowerInvariant();

            if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                ViewBag.Error = "Geçerli bir e-posta adresi giriniz.";
                return View();
            }

            if (password.Length < 6)
            {
                ViewBag.Error = "Şifre en az 6 karakter olmalıdır.";
                return View();
            }

            var exists = _context.AppUsers.Any(x => x.Email == email);
            if (exists)
            {
                ViewBag.Error = "Bu e-posta zaten kayıtlı.";
                return View();
            }

            var tenant = new Tenant
            {
                CompanyName = companyName.Trim(),
                PackageName = "Starter",
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.Tenants.Add(tenant);
            _context.SaveChanges();

            var user = new AppUser
            {
                TenantId = tenant.Id,
                FullName = fullName.Trim(),
                Email = email,
                PasswordHash = PasswordHelper.Hash(password),
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.AppUsers.Add(user);
            _context.SaveChanges();

            TempData["Success"] = "Hesabınız oluşturuldu. Giriş yapabilirsiniz.";
            return RedirectToAction("Login");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}
