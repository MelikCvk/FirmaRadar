using System.Security.Cryptography;
using System.Text;
using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Giriş bilgisi şifreli çerezde tutulur; böylece IIS uygulamayı yeniden başlatınca kimse sistemden düşmez.
    /// Kullanıcı ve müşteri durumu her istekte veritabanından okunur: pasife alınan hesap anında kapanır.
    /// </summary>
    public class AuthService
    {
        public const string CookieName = "fr_oturum";
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

        private readonly AppDbContext _context;
        private readonly ITimeLimitedDataProtector _protector;

        public AuthService(AppDbContext context, IDataProtectionProvider provider)
        {
            _context = context;
            _protector = provider.CreateProtector("FirmaRadar.Auth.v1").ToTimeLimitedDataProtector();
        }

        public void SignIn(HttpContext http, AppUser user)
        {
            http.Response.Cookies.Append(CookieName, _protector.Protect($"{user.Id}|{Stamp(user)}", Lifetime), new CookieOptions
            {
                HttpOnly = true,
                Secure = http.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                MaxAge = Lifetime
            });
        }

        public void SignOut(HttpContext http)
        {
            http.Session.Clear();
            http.Response.Cookies.Delete(CookieName);
        }

        public async Task<AppUser?> GetUserAsync(HttpContext http)
        {
            if (!http.Request.Cookies.TryGetValue(CookieName, out var cookie) || string.IsNullOrEmpty(cookie))
                return null;

            string[] parts;
            try { parts = _protector.Unprotect(cookie).Split('|'); }
            catch (CryptographicException) { return null; }

            if (parts.Length != 2 || !int.TryParse(parts[0], out var id))
                return null;

            var user = await _context.AppUsers.AsNoTracking().Include(x => x.Tenant).FirstOrDefaultAsync(x => x.Id == id);

            return user != null && CanSignIn(user) && Stamp(user) == parts[1] ? user : null;
        }

        public static bool CanSignIn(AppUser user) =>
            user.IsActive && (user.Role == "SuperAdmin" || user.Tenant?.IsActive == true);

        /// <summary>Şifre değişince eski çerezler geçersiz olur.</summary>
        private static string Stamp(AppUser user) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.PasswordHash)))[..16];
    }
}
