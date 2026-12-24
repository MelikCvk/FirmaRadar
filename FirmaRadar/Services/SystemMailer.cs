namespace FirmaRadar.Services
{
    /// <summary>FirmaRadar'ın kendi maillerini arka planda gönderir; sayfa yanıt süresinden bir hesabın var olup olmadığı anlaşılmaz.</summary>
    public class SystemMailer(IServiceProvider services, SiteSettings settings, ILogger<SystemMailer> logger)
    {
        public bool IsConfigured => settings.SystemMail != null;

        public void Queue(string to, string subject, string text)
        {
            if (settings.SystemMail is not { } mail)
                return;

            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = services.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<EmailService>().SendAsync(mail, EmailService.BuildSystemMessage(mail, to, subject, text));
                }
                catch (Exception ex) { logger.LogError(ex, "Sistem maili gönderilemedi: {Subject}", subject); }
            });
        }
    }
}
