using System.Globalization;
using FirmaRadar.Data;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Bütün sitenin Google'a yaptığı istekleri aylık sayar ve sınırda keser; böylece ücretsiz kullanım aşılmaz.
    /// Google ayı Pasifik saatine göre başlatır, sayaç da öyle döner.
    /// </summary>
    public class GoogleQuota(IServiceProvider services, SiteSettings settings)
    {
        /// <summary>Google'ın aylık ücretsiz 1.000 isteğinin biraz altı.</summary>
        public const int Default = 950;

        public int Limit => int.TryParse(settings["GoogleSinir"], NumberStyles.None, CultureInfo.InvariantCulture, out var x) ? x : Default;

        private static string Key => "GoogleSayac-" + TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles")).ToString("yyyyMM", CultureInfo.InvariantCulture);

        public async Task<int> RemainingAsync()
        {
            var key = Key;
            using var scope = services.CreateScope();
            var value = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SystemSettings.Where(x => x.Key == key).Select(x => x.Value).FirstOrDefaultAsync();
            return Math.Max(0, Limit - (int.TryParse(value, out var used) ? used : 0));
        }

        /// <summary>İstekten önce çağrılır; sınır dolduysa false. Aynı anda gelen istekler sınırı aşamaz.</summary>
        public async Task<bool> TryUseAsync()
        {
            string key = Key;
            var limit = Limit;
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
            await db.ExecuteSqlInterpolatedAsync($"INSERT OR IGNORE INTO SystemSettings (Key, Value) VALUES ({key}, '0')");
            return await db.ExecuteSqlInterpolatedAsync($"UPDATE SystemSettings SET Value = CAST(CAST(Value AS INTEGER) + 1 AS TEXT) WHERE Key = {key} AND CAST(Value AS INTEGER) < {limit}") == 1;
        }

        /// <summary>Google'ın geri çevirdiği istek ücretlendirilmez.</summary>
        public async Task ReturnAsync()
        {
            string key = Key;
            using var scope = services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync($"UPDATE SystemSettings SET Value = CAST(CAST(Value AS INTEGER) - 1 AS TEXT) WHERE Key = {key} AND CAST(Value AS INTEGER) > 0");
        }
    }
}
