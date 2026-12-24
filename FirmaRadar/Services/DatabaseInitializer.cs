using System.Security.Cryptography;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Tabloları kurar ve başlangıç verisini ekler. Veritabanı hazır değilse site "hazırlanıyor" sayfası gösterir
    /// ve aralıklarla yeniden dener; yarım çalışan bir site açılmaz.
    /// </summary>
    public class DatabaseInitializer
    {
        private const string OldDefaultPassword = "Admin123!";

        private readonly IServiceProvider _services;
        private readonly AppPaths _paths;
        private readonly ILogger<DatabaseInitializer> _logger;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private volatile bool _ready;
        private DateTime _nextTry = DateTime.MinValue;

        public DatabaseInitializer(IServiceProvider services, AppPaths paths, ILogger<DatabaseInitializer> logger)
        {
            _services = services;
            _paths = paths;
            _logger = logger;
        }

        /// <summary>Ziyaretçiye gösterilebilir, gizli bilgi içermeyen neden.</summary>
        public string Problem { get; private set; } = "";

        public async Task<bool> EnsureReadyAsync()
        {
            if (_ready)
                return true;

            await _lock.WaitAsync();
            try
            {
                if (_ready || DateTime.UtcNow < _nextTry)
                    return _ready;

                await InitializeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Veritabanı hazırlanamadı");
                Problem = "Veritabanına bağlanılamadı ya da tablolar kurulamadı.";
            }
            finally
            {
                _nextTry = DateTime.UtcNow.AddSeconds(15);
                _lock.Release();
            }

            return _ready;
        }

        private async Task InitializeAsync()
        {
            using var scope = _services.CreateScope();

            if (string.IsNullOrWhiteSpace(scope.ServiceProvider.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")))
            {
                Problem = "Veritabanı bağlantısı tanımlı değil (App_Data/ayarlar.json).";
                return;
            }

            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Bu koddan daha yeni bir sürümün veritabanına dokunma: tablolar uyuşmaz
            if (await db.Database.CanConnectAsync())
            {
                var unknown = (await db.Database.GetAppliedMigrationsAsync()).Except(db.Database.GetMigrations()).ToList();
                if (unknown.Count > 0)
                {
                    _logger.LogCritical("Veritabanı başka bir sürüme ait, dokunulmadı. Tanınmayan adımlar: {Unknown}", string.Join(", ", unknown));
                    Problem = "Veritabanı uygulamanın başka bir sürümüne ait; boş bir veritabanı kullanın.";
                    return;
                }
            }

            await db.Database.MigrateAsync();
            await SeedAsync(db);

            Problem = "";
            _ready = true;
        }

        private async Task SeedAsync(AppDbContext db)
        {
            if (!await db.SubscriptionPlans.AnyAsync())
            {
                db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan { PlanName = "Starter", LeadLimit = 500, MailLimit = 100, SmsLimit = 50, SearchLimit = 100, MonthlyPrice = 499 },
                    new SubscriptionPlan { PlanName = "Pro", LeadLimit = 5000, MailLimit = 2000, SmsLimit = 500, SearchLimit = 500, MonthlyPrice = 1499 },
                    new SubscriptionPlan { PlanName = "Enterprise", SearchLimit = 2000, MonthlyPrice = 4999, IsUnlimited = true });
            }

            if (!await db.SectorOptions.AnyAsync())
                db.SectorOptions.AddRange(SectorOptions.All.Select((name, i) => new SectorOption { Name = name, SortOrder = i + 1 }));

            if (!await db.MailTemplates.AnyAsync(x => x.IsSystemTemplate))
                db.MailTemplates.AddRange(DefaultMailTemplates.All());

            // Eski sürümün herkesçe bilinen varsayılan şifresiyle duran yöneticiler kapatılır
            foreach (var admin in await db.AppUsers.Where(x => x.Role == "SuperAdmin" && x.IsActive).ToListAsync())
            {
                if (PasswordHelper.Verify(OldDefaultPassword, admin.PasswordHash))
                {
                    admin.IsActive = false;
                    _logger.LogWarning("Varsayılan şifreli yönetici hesabı kapatıldı (Id {Id}). Kurulum sayfasından yeniden açın.", admin.Id);
                }
            }

            await db.SaveChangesAsync();

            if (await NeedsSetupAsync(db) && !File.Exists(_paths.SetupCodeFile))
                await File.WriteAllTextAsync(_paths.SetupCodeFile, Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
        }

        public static async Task<bool> NeedsSetupAsync(AppDbContext db) =>
            !await db.AppUsers.AnyAsync(x => x.Role == "SuperAdmin" && x.IsActive);
    }
}
