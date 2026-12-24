using FirmaRadar.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>Veritabanının her gün tutarlı bir kopyasını App_Data/yedekler klasörüne alır; son 14 kopyayı saklar.</summary>
    public class BackupService(IServiceProvider services, DatabaseInitializer database, AppPaths paths, ILogger<BackupService> logger) : BackgroundService
    {
        public const int Keep = 14;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                while (true)
                {
                    await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
                    if (await database.EnsureReadyAsync()) Run();
                    await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) { }
        }

        public void Run()
        {
            var file = Path.Combine(paths.BackupDirectory, $"gunluk-{DateTime.Now:yyyyMMdd}.db");
            try
            {
                if (File.Exists(file)) return;

                using var scope = services.CreateScope();
                Copy(scope.ServiceProvider.GetRequiredService<AppDbContext>(), file);

                foreach (var old in Directory.GetFiles(paths.BackupDirectory, "gunluk-*.db").OrderDescending().Skip(Keep))
                    File.Delete(old);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
            {
                logger.LogError(ex, "Günlük yedek alınamadı");
            }
        }

        /// <summary>Önce geçici dosyaya yazar; yarım kalmış yedek gerçek yedek gibi görünmez.</summary>
        public static void Copy(AppDbContext db, string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temp = file + ".yeni";
            File.Delete(temp);
            db.Database.ExecuteSql($"VACUUM INTO {temp}");
            File.Move(temp, file, overwrite: true);
        }
    }
}
