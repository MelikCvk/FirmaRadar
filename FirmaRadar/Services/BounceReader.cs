using System.Text.RegularExpressions;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Mail sunucusu "gönderildi" dedikten sonra ulaşmayan mailin nedeni, gönderen kutusuna düşen "teslim edilemedi" bildiriminde yazar.
    /// Kutudan yalnızca bu bildirimler okunur; hiçbir şey silinmez ya da okundu yapılmaz.
    /// </summary>
    public class BounceReader
    {
        public record Bounce(DateTimeOffset Date, string Recipient, string Reason);

        public virtual async Task<List<Bounce>> ReadAsync(TenantMailSetting setting, CancellationToken ct)
        {
            using var imap = new ImapClient { Timeout = 15_000 };
            var gmail = setting.SmtpHost.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase);
            await imap.ConnectAsync(ImapHost(setting.SmtpHost), 993, SecureSocketOptions.SslOnConnect, ct);
            await imap.AuthenticateAsync(setting.MailAddress, gmail ? setting.MailPassword.Replace(" ", "") : setting.MailPassword, ct);

            var found = new List<Bounce>();
            var folders = new List<IMailFolder> { imap.Inbox };
            if (imap.Capabilities.Contains(ImapCapability.SpecialUse) && imap.GetFolder(SpecialFolder.Junk) is { } junk) folders.Add(junk);

            foreach (var folder in folders)
            {
                await folder.OpenAsync(FolderAccess.ReadOnly, ct);
                var ids = await folder.SearchAsync(SearchQuery.SentSince(DateTime.Today.AddDays(-7))
                    .And(SearchQuery.FromContains("mailer-daemon").Or(SearchQuery.FromContains("postmaster"))), ct);
                foreach (var item in await folder.FetchAsync(ids.TakeLast(20).ToList(), MessageSummaryItems.UniqueId | MessageSummaryItems.Size, ct))
                    if (item.Size < 2_000_000) found.Add(Parse(await folder.GetMessageAsync(item.UniqueId, ct)));
            }

            await imap.DisconnectAsync(true, ct);
            return found.OrderByDescending(x => x.Date).Take(20).ToList();
        }

        private static string ImapHost(string smtp) => smtp.ToLowerInvariant() switch
        {
            "smtp.office365.com" => "outlook.office365.com",
            var x when x.StartsWith("smtp.", StringComparison.Ordinal) => "imap." + x[5..],
            var x => x
        };

        public static Bounce Parse(MimeMessage message)
        {
            string? recipient = null, reason = null;
            foreach (var group in message.BodyParts.OfType<MessageDeliveryStatus>().SelectMany(x => x.StatusGroups))
            {
                recipient ??= group["Final-Recipient"] ?? group["Original-Recipient"];
                reason ??= group["Diagnostic-Code"] ?? group["Status"];
            }

            // Standart bildirim eklemeyen sunucular: neden düz yazıdadır
            var text = message.TextBody ?? Regex.Replace(message.HtmlBody ?? "", "<[^>]+>", " ");
            reason ??= Regex.Match(text, @"^.*\b[45]\d\d[ -].*$", RegexOptions.Multiline) is { Success: true } line ? line.Value : text;
            recipient ??= Regex.Match(text, @"[\w.+-]+@[\w-]+(\.[\w-]+)+").Value;

            return new Bounce(message.Date, Clean(recipient, 150), Clean(reason, 400));
        }

        private static string Clean(string s, int max) =>
            Text.Cut(Regex.Replace(Regex.Replace(s, @"^\s*(rfc822|smtp)\s*;", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim(), max) ?? "";
    }
}
