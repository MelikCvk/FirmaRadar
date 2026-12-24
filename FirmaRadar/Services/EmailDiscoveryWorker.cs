using FirmaRadar.Data;
using FirmaRadar.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>Sıradaki firmaların sitesinde e-posta arar. Sıra veritabanındadır; uygulama yeniden başlarsa kaldığı yerden sürer.</summary>
    public class EmailDiscoveryWorker(IServiceProvider services, DatabaseInitializer database, EmailFinder finder, ILogger<EmailDiscoveryWorker> logger) : BackgroundService
    {
        private readonly SemaphoreSlim _wake = new(0, 1);

        public void Wake()
        {
            try { _wake.Release(); }
            catch (SemaphoreFullException) { }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    while (await database.EnsureReadyAsync() && await RunBatchAsync(stoppingToken) > 0) { }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "E-posta araması durdu, yeniden denenecek");
                }

                try { await _wake.WaitAsync(TimeSpan.FromMinutes(1), stoppingToken); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task<int> RunBatchAsync(CancellationToken ct)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Bir müşterinin binlerce firması diğerlerini bekletmesin: her turda müşteri başına en çok 4
            var ids = (await db.Leads.Where(x => x.EmailStatus == EmailStatuses.Queued)
                    .Select(x => new { x.TenantId, x.Id }).ToListAsync(ct))
                .GroupBy(x => x.TenantId).SelectMany(g => g.OrderBy(x => x.Id).Take(4)).Take(8).Select(x => x.Id).ToList();

            var leads = await db.Leads.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);

            var results = await Task.WhenAll(leads.Select(async lead =>
            {
                try
                {
                    var email = string.IsNullOrWhiteSpace(lead.Website) ? null : await finder.FindAsync(lead.Website, ct);
                    return (lead.Id, Email: email, Status: email == null ? EmailStatuses.NotFound : EmailStatuses.Found);
                }
                catch (HttpRequestException) { return (lead.Id, Email: null, Status: EmailStatuses.Error); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Tek bir bozuk site sırayı tıkamasın
                    logger.LogWarning(ex, "Firma sitesi okunamadı (firma {Id})", lead.Id);
                    return (lead.Id, Email: null, Status: EmailStatuses.Error);
                }
            }));

            foreach (var (id, email, status) in results)
            {
                if (email != null)
                    await db.Leads.Where(x => x.Id == id && (x.Email == null || x.Email == "")) // elle yazılan adres ezilmez
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.Email, email), ct);

                await db.Leads.Where(x => x.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.EmailStatus, status).SetProperty(x => x.EmailCheckedAt, DateTime.Now), ct);
            }

            return results.Length;
        }
    }
}
