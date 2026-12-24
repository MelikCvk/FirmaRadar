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
        /// <summary>Google'ın aylık ücretsiz 1.000 isteğinin biraz altı; müşterilerin toplam payı bunun içindedir.</summary>
        public const int Default = 950, CustomerDefault = 500;

        public int Limit => Read("GoogleSinir", Default);
        public int CustomerLimit => Read("GoogleMusteriSinir", CustomerDefault);

        private int Read(string key, int fallback) => int.TryParse(settings[key], NumberStyles.None, CultureInfo.InvariantCulture, out var x) ? x : fallback;

        private static string Month => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles")).ToString("yyyyMM", CultureInfo.InvariantCulture);
        private static string TotalKey => "GoogleSayac-" + Month;
        private static string CustomerKey => "GoogleMusteriSayac-" + Month;

        /// <summary>Müşteri için kendi payından ve toplamdan hangisi azsa o kalır.</summary>
        public async Task<int> RemainingAsync(bool customer = false)
        {
            string total = TotalKey, share = CustomerKey;
            using var scope = services.CreateScope();
            var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SystemSettings.AsNoTracking()
                .Where(x => x.Key == total || x.Key == share).ToDictionaryAsync(x => x.Key, x => x.Value);
            int Left(string key, int limit) => Math.Max(0, limit - (int.TryParse(rows.GetValueOrDefault(key), out var used) ? used : 0));
            return customer ? Math.Min(Left(total, Limit), Left(share, CustomerLimit)) : Left(total, Limit);
        }

        /// <summary>İstekten önce çağrılır; sınır dolduysa false. Aynı anda gelen istekler sınırı aşamaz.</summary>
        public async Task<bool> TryUseAsync(bool customer = false)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var share = CustomerKey;
            if (customer && !await AddAsync(db, share, CustomerLimit)) return false;
            if (await AddAsync(db, TotalKey, Limit)) return true;
            if (customer) await SubtractAsync(db, share);
            return false;
        }

        /// <summary>Google'ın geri çevirdiği istek ücretlendirilmez.</summary>
        public async Task ReturnAsync(bool customer = false)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SubtractAsync(db, TotalKey);
            if (customer) await SubtractAsync(db, CustomerKey);
        }

        private static async Task<bool> AddAsync(AppDbContext db, string key, int limit)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT OR IGNORE INTO SystemSettings (Key, Value) VALUES ({key}, '0')");
            return await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE SystemSettings SET Value = CAST(CAST(Value AS INTEGER) + 1 AS TEXT) WHERE Key = {key} AND CAST(Value AS INTEGER) < {limit}") == 1;
        }

        private static Task SubtractAsync(AppDbContext db, string key) =>
            db.Database.ExecuteSqlInterpolatedAsync($"UPDATE SystemSettings SET Value = CAST(CAST(Value AS INTEGER) - 1 AS TEXT) WHERE Key = {key} AND CAST(Value AS INTEGER) > 0");
    }
}
