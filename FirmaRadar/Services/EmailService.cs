using FirmaRadar.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FirmaRadar.Services
{
    public class EmailService
    {
        public async Task SendAsync(
            TenantMailSetting setting,
            string toEmail,
            string subject,
            string body)
        {
            var message = new MimeMessage();

            message.From.Add(new MailboxAddress(
                setting.SenderName,
                setting.MailAddress));

            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;

            message.Body = new TextPart("html")
            {
                Text = body
            };

            using var smtp = new SmtpClient();

            await smtp.ConnectAsync(
                setting.SmtpHost,
                setting.SmtpPort,
                SecureSocketOptions.StartTls);

            await smtp.AuthenticateAsync(
                setting.MailAddress,
                setting.MailPassword);

            await smtp.SendAsync(message);
            await smtp.DisconnectAsync(true);
        }
    }
}