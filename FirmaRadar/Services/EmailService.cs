using System.Net;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FirmaRadar.Services
{
    public class EmailService
    {
        public static readonly int[] AllowedPorts = [587, 465, 2525, 25];

        public static MimeMessage BuildMessage(TenantMailSetting setting, string toEmail, string subject, string body, string unsubscribeUrl,
            MailTemplate? design = null, string? heading = null, string siteUrl = "")
        {
            var message = new MimeMessage();

            message.From.Add(new MailboxAddress(setting.SenderName, setting.MailAddress));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Headers.Add("List-Unsubscribe", $"<{unsubscribeUrl}>");
            // Gmail ve Yahoo toplu gönderenden tek tıkla çıkış ister
            message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
            Identify(message, setting);

            var sender = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(setting.SenderName) ? setting.MailAddress : setting.SenderName);

            var footer = $"<p style=\"margin-top:32px;font-size:12px;color:#6b7480\">Bu e-postayı {sender} gönderdi. " +
                         $"Bir daha almak istemiyorsanız <a href=\"{WebUtility.HtmlEncode(unsubscribeUrl)}\">listeden çıkabilirsiniz</a>.</p>";

            if (design is { IsDesigned: true })
            {
                var senderName = string.IsNullOrWhiteSpace(setting.SenderName) ? setting.MailAddress : setting.SenderName;
                var link = Text.SafeUrl(design.ButtonUrl);
                // Düz yazı kopyası: görsel açmayan programlar ve istenmeyen posta denetimleri için
                message.Body = new MultipartAlternative
                {
                    new TextPart("plain") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = $"{heading}\n\n{body}\n\n{(link == "#" ? "" : $"{design.ButtonText}: {link}\n\n")}Listeden çıkmak için: {unsubscribeUrl}" },
                    new TextPart("html") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = MailDesign.Page(MailDesign.Render(design, heading ?? "", body, senderName, siteUrl), footer) }
                };
                return message;
            }

            message.Body = new TextPart("html") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = MailDesign.Plain(body) + "\n" + footer };

            return message;
        }

        /// <summary>
        /// Sade biçim: düz yazı ile HTML birlikte, kısa metin, en çok bir düğme. Çıkış bağlantısı verilmezse alıcı maili yanıtlayarak çıkar.
        /// </summary>
        public static MimeMessage BuildSimple(TenantMailSetting setting, string toEmail, string subject, string text, string? buttonText = null, string? buttonUrl = null, string? unsubscribeUrl = null)
        {
            var message = BuildSystemMessage(setting, toEmail, subject, "");
            var sender = string.IsNullOrWhiteSpace(setting.SenderName) ? setting.MailAddress : setting.SenderName;
            var link = Text.SafeUrl(buttonUrl);
            const string leave = "Bir daha yazmamızı istemezseniz bu maili \"çıkar\" diye yanıtlamanız yeterli.";
            string E(string s) => WebUtility.HtmlEncode(s);

            var paragraphs = string.Concat(text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
                .Select(x => $"<p style=\"margin:0 0 16px;font-size:16px;line-height:1.6;color:#1f2937\">{E(x.Trim()).Replace("\n", "<br>")}</p>"));
            var button = link == "#" ? "" : $"<p style=\"margin:8px 0 24px\"><a href=\"{E(link)}\" style=\"display:inline-block;padding:14px 28px;background:#1a9b6c;color:#ffffff;font-size:16px;font-weight:700;text-decoration:none;border-radius:10px\">{E(buttonText ?? "İncele")}</a></p>";
            var footer = E(leave);
            if (unsubscribeUrl != null)
            {
                message.Headers.Add("List-Unsubscribe", $"<{unsubscribeUrl}>");
                message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
                footer = $"Bir daha almak istemiyorsanız <a href=\"{E(unsubscribeUrl)}\">listeden çıkabilirsiniz</a>.";
            }

            message.Body = new MultipartAlternative
            {
                new TextPart("plain") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = $"{text}\n\n{(link == "#" ? "" : $"{link}\n\n")}{sender}\n\n{(unsubscribeUrl == null ? leave : $"Listeden çıkmak için: {unsubscribeUrl}")}" },
                new TextPart("html") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = $"<!DOCTYPE html>\n<html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{E(subject)}</title></head>\n<body style=\"margin:0;padding:24px 12px;background:#f1f5f9;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif\">\n<div style=\"max-width:560px;margin:0 auto;padding:28px;background:#ffffff;border-radius:16px\">\n{paragraphs}\n{button}\n<p style=\"margin:0 0 16px;font-size:16px;color:#1f2937\">{E(sender)}</p>\n<p style=\"margin:0;padding-top:16px;border-top:1px solid #e5e7eb;font-size:13px;color:#6b7280\">{footer}</p>\n</div>\n</body></html>" }
            };
            return message;
        }

        /// <summary>
        /// İleti kimliği sunucu bilgisayarının adını değil gönderenin alan adını taşısın. Metinler de her sunucudan bozulmadan geçecek
        /// biçimde kodlanır: yolda yeniden kodlanan mailin DKIM imzası bozulur ve mail spam'e düşer.
        /// </summary>
        private static void Identify(MimeMessage message, TenantMailSetting setting)
        {
            var domain = setting.MailAddress.Split('@')[^1];
            if (Uri.CheckHostName(domain) == UriHostNameType.Dns) message.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(domain);
        }

        /// <summary>FirmaRadar'ın kendi maili (şifre sıfırlama, demo talebi bildirimi).</summary>
        public static MimeMessage BuildSystemMessage(TenantMailSetting setting, string toEmail, string subject, string text)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(setting.SenderName, setting.MailAddress));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Body = new TextPart("plain") { ContentTransferEncoding = ContentEncoding.QuotedPrintable, Text = text };
            Identify(message, setting);
            return message;
        }

        /// <summary>Gönderim hatasının kullanıcıya gösterilecek Türkçe nedeni.</summary>
        public static string Explain(Exception ex) => ex switch
        {
            AuthenticationException => "Mail adresi veya şifresi kabul edilmedi.",
            SslHandshakeException => "Sunucunun güvenlik sertifikası bu adla uyuşmuyor. Barındırma panelinizden mail için sertifika seçin ya da sunucu adını barındırma firmanızdan öğrenin.",
            System.Net.Sockets.SocketException or TimeoutException or OperationCanceledException => "Mail sunucusuna bağlanılamadı. Sunucu adını ve portu denetleyin.",
            NotSupportedException => "Sunucu bu portta güvenli bağlantı kabul etmiyor. 465 ya da 587'yi deneyin.",
            IOException => "Mail sunucusu bağlantıyı kesti. Adresi, şifreyi ve portu denetleyin.",
            _ => Text.Cut(ex.Message, 300) ?? "Bilinmeyen hata"
        };

        /// <summary>Sunucunun kabul yanıtını döndürür; barındırma firması maili bu yanıttaki numarayla bulur.</summary>
        public virtual async Task<string> SendAsync(TenantMailSetting setting, MimeMessage message)
        {
            if (!AllowedPorts.Contains(setting.SmtpPort))
                throw new InvalidOperationException("SMTP portu 587, 465, 2525 veya 25 olmalı.");

            using var smtp = new SmtpClient { Timeout = 20_000 };

            await smtp.ConnectAsync(setting.SmtpHost, setting.SmtpPort,
                // Aynı makinedeki mail servisi: bağlantı makineden çıkmaz, sertifika "localhost" adına olmaz
                setting is { SmtpHost: "localhost", SmtpPort: 25 } ? SecureSocketOptions.None
                : setting.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);

            // Google uygulama şifresini boşluklu gösterir; boşluklar şifreye dahil değildir
            var password = setting.SmtpHost.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase)
                ? setting.MailPassword.Replace(" ", "")
                : setting.MailPassword;

            await smtp.AuthenticateAsync(setting.MailAddress, password);
            var answer = await smtp.SendAsync(new MailKit.SendRequest(message));
            await smtp.DisconnectAsync(true);
            return Text.Cut(answer.ResponseText?.Trim(), 200) ?? "";
        }
    }
}
