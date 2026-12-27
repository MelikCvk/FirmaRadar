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
                Problem = "Veritabanı açılamadı ya da tablolar kurulamadı.";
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

            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL");

            // Bu koddan daha yeni bir sürümün veritabanına dokunma: tablolar uyuşmaz
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            var known = db.Database.GetMigrations().ToList();
            if (applied.Except(known).Any())
            {
                _logger.LogCritical("Veritabanı daha yeni bir sürüme ait, dokunulmadı: {Unknown}", string.Join(", ", applied.Except(known)));
                Problem = "Veritabanı uygulamanın daha yeni bir sürümüne ait.";
                return;
            }

            if (known.Except(applied).Any())
            {
                if (applied.Count > 0)
                    BackupService.Copy(db, Path.Combine(_paths.BackupDirectory, $"guncelleme-oncesi-{DateTime.Now:yyyyMMdd-HHmmss}.db"));

                // Önceki güncelleme yarıda kesildiyse kilit satırı kalır ve yeni güncelleme sonsuza dek bekler
                await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS __EFMigrationsLock");
                await db.Database.MigrateAsync();
            }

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
                    new SubscriptionPlan { PlanName = "Pro", LeadLimit = 5000, MailLimit = 2000, SmsLimit = 500, SearchLimit = 500, MonthlyPrice = 1499, IsPopular = true },
                    new SubscriptionPlan { PlanName = "Enterprise", SearchLimit = 2000, MonthlyPrice = 4999, IsUnlimited = true });
            }

            if (!await db.SubscriptionPlans.AnyAsync(x => x.PlanName == SubscriptionPlan.Trial))
                db.SubscriptionPlans.Add(new SubscriptionPlan { PlanName = SubscriptionPlan.Trial, LeadLimit = 20, SearchLimit = 10 });

            if (!await db.SectorOptions.AnyAsync())
                db.SectorOptions.AddRange(SectorOptions.All
                    .SelectMany(c => c.Names.Select(name => (c.Category, name)))
                    .Select((x, i) => new SectorOption { Category = x.Category, Name = x.name, SortOrder = i + 1 }));

            if (!await db.MailTemplates.AnyAsync(x => x.IsSystemTemplate))
                db.MailTemplates.AddRange(DefaultMailTemplates.All());

            // Tasarımlı şablonlar bir kez eklenir; sonradan silinen geri gelmez
            if (!await db.SystemSettings.AnyAsync(x => x.Key == ProductMailTemplates.SeedKey))
            {
                db.MailTemplates.AddRange([ProductMailTemplates.General(), .. ProductMailTemplates.All()]);
                db.SystemSettings.Add(new SystemSetting { Key = ProductMailTemplates.SeedKey, Value = "1" });
            }

            // Görselsiz eklenmiş ürün tasarımlarına görseli bir kez eklenir; metinlere dokunulmaz
            if (!await db.SystemSettings.AnyAsync(x => x.Key == ProductMailTemplates.ImageKey))
            {
                foreach (var x in ProductMailTemplates.All().Where(x => x.ImageUrl != null))
                    await db.MailTemplates.Where(t => t.IsDesigned && t.LogoUrl == x.LogoUrl && t.ImageUrl == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.ImageUrl, x.ImageUrl));
                db.SystemSettings.Add(new SystemSetting { Key = ProductMailTemplates.ImageKey, Value = "1" });
            }

            // WhatsApp düğmesi yalnızca metni hiç değiştirilmemiş ürün tasarımlarına bir kez eklenir
            if (!await db.SystemSettings.AnyAsync(x => x.Key == ProductMailTemplates.WhatsAppKey))
            {
                foreach (var x in ProductMailTemplates.Previous())
                {
                    var old = x.Body.Replace(ProductMailTemplates.WhatsAppLine, "");
                    await db.MailTemplates.Where(t => t.IsDesigned && t.LogoUrl == x.LogoUrl && t.Body == old).ExecuteUpdateAsync(s => s.SetProperty(t => t.Body, x.Body));
                }
                db.SystemSettings.Add(new SystemSetting { Key = ProductMailTemplates.WhatsAppKey, Value = "1" });
            }

            // Kazanç anlatan metinler: yalnızca yöneticinin, metni hiç değiştirilmemiş ürün tasarımlarına bir kez yazılır.
            // Konu, başlık ve düğme ayrı ayrı denetlenir; elle değiştirilen alan olduğu gibi kalır.
            if (!await db.SystemSettings.AnyAsync(x => x.Key == ProductMailTemplates.BenefitKey))
            {
                foreach (var x in ProductMailTemplates.All())
                {
                    var old = ProductMailTemplates.Previous().Concat(ProductMailTemplates.PreviousWarm()).Concat(ProductMailTemplates.PreviousBenefit()).Where(o => o.LogoUrl == x.LogoUrl).ToList();
                    var bodies = old.Select(o => o.Body).ToList();
                    foreach (var t in await db.MailTemplates.Where(t => t.TenantId == null && t.IsDesigned && t.LogoUrl == x.LogoUrl && bodies.Contains(t.Body)).ToListAsync())
                    {
                        t.Body = x.Body;
                        if (old.Any(o => o.Subject == t.Subject)) t.Subject = x.Subject;
                        if (old.Any(o => o.Heading == t.Heading)) t.Heading = x.Heading;
                        if (old.Any(o => o.ButtonText == t.ButtonText && o.ButtonUrl == t.ButtonUrl)) (t.ButtonText, t.ButtonUrl) = (x.ButtonText, x.ButtonUrl);
                    }
                }

                db.SystemSettings.Add(new SystemSetting { Key = ProductMailTemplates.BenefitKey, Value = "1" });
            }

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
