using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Toplu gönderimleri arka planda yapar; her turda her müşteriden bir ileti gönderir, kimse kimseyi beklemez.
    /// Sıra veritabanındadır, uygulama yeniden başlarsa kaldığı yerden sürer.
    /// </summary>
    public class BulkWorker(IServiceProvider services, DatabaseInitializer database, IConfiguration configuration, ILogger<BulkWorker> logger) : BackgroundService
    {
        private readonly SemaphoreSlim _wake = new(0, 1);

        // Mail sağlayıcıları art arda hızlı gönderimi spam sayar
        private TimeSpan Pause => TimeSpan.FromMilliseconds(configuration.GetValue("TopluGonderim:BeklemeMs", 1500));

        public void Wake()
        {
            try { _wake.Release(); }
            catch (SemaphoreFullException) { }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var recovered = false;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (await database.EnsureReadyAsync())
                    {
                        if (!recovered)
                        {
                            await RecoverAsync();
                            recovered = true;
                        }

                        while (await RunRoundAsync(stoppingToken)) await Task.Delay(Pause, stoppingToken);
                    }

                    await _wake.WaitAsync(TimeSpan.FromMinutes(1), stoppingToken);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Toplu gönderim durdu, yeniden denenecek");
                    try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
                    catch (OperationCanceledException) { return; }
                }
            }
        }

        /// <summary>Tam gönderilirken kapanan ileti gitmiş olabilir; ikinci kez göndermektense gitmedi sayılır.</summary>
        private async Task RecoverAsync()
        {
            using var scope = services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().BulkJobItems.Where(x => x.Status == BulkJobItem.Sending)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, BulkJobItem.Failed).SetProperty(x => x.Error, "Sunucu yeniden başladı; gidip gitmediği bilinmiyor."));
        }

        private async Task<bool> RunRoundAsync(CancellationToken ct)
        {
            List<int> jobs;
            using (var scope = services.CreateScope())
                jobs = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().BulkJobs
                        .Where(x => x.Status == BulkJob.Running).Select(x => new { x.Id, x.TenantId, x.Type }).ToListAsync(ct))
                    .GroupBy(x => (x.TenantId, x.Type)).Select(g => g.Min(x => x.Id)).ToList();

            foreach (var id in jobs)
            {
                ct.ThrowIfCancellationRequested();
                using var scope = services.CreateScope();
                await SendNextAsync(scope.ServiceProvider, id);
            }

            return jobs.Count > 0;
        }

        private static async Task SendNextAsync(IServiceProvider sp, int jobId)
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var sender = sp.GetRequiredService<MessageSender>();
            var job = await db.BulkJobs.AsNoTracking().Include(x => x.Tenant).FirstAsync(x => x.Id == jobId);

            Task Finish(string status, string? error = null) => db.BulkJobs.Where(x => x.Id == jobId && x.Status == BulkJob.Running)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status).SetProperty(x => x.Error, error).SetProperty(x => x.CompletedAt, DateTime.Now));

            if (job.TenantId is { } tenantId && (job.Tenant?.IsActive != true || await sp.GetRequiredService<LimitService>().IsExpiredAsync(tenantId)))
            {
                await Finish(BulkJob.Stopped, "Hesap kapalı ya da süresi doldu.");
                return;
            }

            var item = await db.BulkJobItems.AsNoTracking().Where(x => x.BulkJobId == jobId && x.Status == BulkJobItem.Queued).OrderBy(x => x.Id).FirstOrDefaultAsync();
            if (item == null)
            {
                await Finish(BulkJob.Done);
                return;
            }

            await db.BulkJobItems.Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, BulkJobItem.Sending));

            var lead = await db.Leads.FirstOrDefaultAsync(x => x.Id == item.LeadId);
            if (lead == null) // firma bu arada silindi
            {
                await db.BulkJobItems.Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, BulkJobItem.Skipped).SetProperty(x => x.Error, "Firma silindi."));
                return;
            }

            string? error;
            try
            {
                if (job.Type == BulkJob.Mail)
                    error = await sender.MailSettingAsync(job.TenantId) is { } mail
                        ? await sender.MailAsync(job.TenantId, mail, lead, job.Subject!, job.Message, job.MailTemplateId, job.SiteUrl)
                        : MessageSender.NoMailSetting;
                else
                    error = await sender.SmsSettingAsync(job.TenantId) is { } sms
                        ? await sender.SmsAsync(job.TenantId, sms, lead, job.Message)
                        : MessageSender.NoSmsSetting;
            }
            catch (Exception ex)
            {
                sp.GetRequiredService<ILogger<BulkWorker>>().LogError(ex, "Toplu gönderim {JobId}: ileti gönderilemedi", jobId);
                error = "Beklenmeyen hata: " + Helpers.Text.Cut(ex.Message, 250);
            }

            // Hak bittiyse ya da ayar yoksa ileti hiç denenmemiştir; kalanların hepsi aynı sonucu alır
            var fatal = error is MessageSender.QuotaMail or MessageSender.QuotaSms or MessageSender.NoMailSetting or MessageSender.NoSmsSetting;
            var status = error == null ? BulkJobItem.Sent : fatal ? BulkJobItem.Queued : lead.UnsubscribedAt != null ? BulkJobItem.Skipped : BulkJobItem.Failed;

            await db.BulkJobItems.Where(x => x.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status).SetProperty(x => x.Error, error));

            if (fatal)
            {
                await Finish(BulkJob.Stopped, error);
                return;
            }

            // Baştan hep hata geliyorsa ayar yanlıştır; bütün listeyi boşuna deneme
            if (status == BulkJobItem.Failed &&
                !await db.BulkJobItems.AnyAsync(x => x.BulkJobId == jobId && x.Status == BulkJobItem.Sent) &&
                await db.BulkJobItems.CountAsync(x => x.BulkJobId == jobId && x.Status == BulkJobItem.Failed) >= 3)
                await Finish(BulkJob.Stopped, "İlk 3 ileti gönderilemedi, işlem durduruldu: " + error);
        }
    }
}
