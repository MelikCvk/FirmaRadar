using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>Tek bir firmaya mail/SMS gönderir. Tekil ve toplu gönderim aynı kuralları kullanır.</summary>
    public class MessageSender(AppDbContext db, EmailService email, SmsProviderFactory sms, LimitService limits, UnsubscribeLinks links, SiteSettings settings, ILogger<MessageSender> logger)
    {
        public const string QuotaMail = "Bu ayki mail hakkınız doldu.", QuotaSms = "Bu ayki SMS hakkınız doldu.";
        public const string LeaveNote = "Bir daha mail almak istemezseniz bu maili \"çıkar\" diye yanıtlamanız yeterli.";
        public const string NoMailSetting = "Mail ayarları eksik. Önce Ayarlar → Mail Ayarları ekranından mail hesabınızı girin.";
        public const string NoSmsSetting = "SMS ayarları bulunamadı. Ayarlar bölümünden SMS sağlayıcı bilgilerini girin.";

        public async Task<TenantMailSetting?> MailSettingAsync(int? tenantId)
        {
            // Yönetici, sistem mailinden gönderir
            if (tenantId == null) return settings.SystemMail;

            var s = await db.TenantMailSettings.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId);
            return s == null || string.IsNullOrWhiteSpace(s.SmtpHost) || string.IsNullOrEmpty(s.MailPassword) ? null : s;
        }

        /// <summary>Deneme mailinin gideceği adres. Yönetici istediği adresi yazar; müşteride giriş e-postasıdır (paket sınırı dolanılmasın). Geçersizse null.</summary>
        public async Task<string?> TestRecipientAsync(int? userId, int? tenantId, string? to)
        {
            if (tenantId != null || string.IsNullOrWhiteSpace(to))
                return await db.AppUsers.Where(x => x.Id == userId).Select(x => x.Email).FirstOrDefaultAsync();
            return to.Length <= 150 && System.Net.Mail.MailAddress.TryCreate(to.Trim(), out var a) && a.Address == to.Trim() ? a.Address : null;
        }

        public Task<TenantSmsSetting?> SmsSettingAsync(int? tenantId) =>
            db.TenantSmsSettings.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IsActive);

        /// <summary>Hata metni; gönderildiyse null.</summary>
        public async Task<string?> MailAsync(int? tenantId, TenantMailSetting setting, Lead lead, string subject, string body, int? templateId, string siteUrl, string status = "Mail Atıldı", bool single = false)
        {
            if (string.IsNullOrEmpty(lead.Email)) return "Firmanın e-posta adresi yok.";
            if (lead.UnsubscribedAt != null) return "Bu firma ileti almak istemiyor (listeden çıktı).";

            subject = Fill(subject, lead);
            body = MailDesign.FillWhatsApp(body, tenantId == null ? settings.WhatsAppAdresi : null);
            var design = templateId == null ? null : await db.MailTemplates.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == templateId && x.IsDesigned && (x.IsSystemTemplate || x.TenantId == tenantId));
            MimeKit.MimeMessage message;
            try { message = EmailService.BuildMessage(setting, lead.Email, subject, Fill(body, lead), single ? null : links.Create(siteUrl, lead.Id), design, Fill(design?.Heading ?? "", lead), siteUrl); }
            catch (MimeKit.ParseException) { return "Firmanın e-posta adresi geçersiz: " + lead.Email; }

            var error = await DeliverAsync(tenantId, setting, lead, lead.Email, subject, message, status);

            if (error == null && templateId != null)
                await db.MailTemplates.Where(x => x.Id == templateId && (x.IsSystemTemplate || x.TenantId == tenantId))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsageCount, x => x.UsageCount + 1));

            return error;
        }

        /// <summary>Tek kişiye elle yazılan düz yazı mail: tasarım, görsel ve toplu gönderim başlığı yok. Hata metni; gönderildiyse null.</summary>
        public async Task<string?> PersonalMailAsync(int? tenantId, TenantMailSetting setting, Lead lead, string subject, string body, string status)
        {
            if (string.IsNullOrEmpty(lead.Email)) return "Firmanın e-posta adresi yok.";
            if (lead.UnsubscribedAt != null) return "Bu firma ileti almak istemiyor (listeden çıktı).";

            var text = $"{body.Trim()}\n\n{(string.IsNullOrWhiteSpace(setting.SenderName) ? setting.MailAddress : setting.SenderName)}\n\n{LeaveNote}";
            MimeKit.MimeMessage message;
            try { message = EmailService.BuildSystemMessage(setting, lead.Email, subject, text); }
            catch (MimeKit.ParseException) { return "Firmanın e-posta adresi geçersiz: " + lead.Email; }

            return await DeliverAsync(tenantId, setting, lead, lead.Email, subject, message, status);
        }

        private async Task<string?> DeliverAsync(int? tenantId, TenantMailSetting setting, Lead lead, string to, string subject, MimeKit.MimeMessage message, string status)
        {
            if (!await limits.TryConsumeAsync(tenantId, UsageKind.Mail)) return QuotaMail;

            string? error = null;
            try { await email.SendAsync(setting, message); }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Mail gönderilemedi (müşteri {TenantId})", tenantId);
                error = EmailService.Explain(ex);
            }

            db.EmailLogs.Add(new EmailLog { LeadId = lead.Id, Email = to, Subject = subject, IsSuccess = error == null, ErrorMessage = Text.Cut(error, 500) });

            if (error == null) LeadStatuses.MarkContacted(lead, status);
            else await limits.RefundAsync(tenantId, UsageKind.Mail);

            await db.SaveChangesAsync();
            return error;
        }

        /// <summary>Hata metni; gönderildiyse null.</summary>
        public async Task<string?> SmsAsync(int? tenantId, TenantSmsSetting setting, Lead lead, string text)
        {
            var phone = Phone.ToMobile(lead.Phone);
            if (phone == null) return "Firmanın cep telefonu numarası yok.";
            if (lead.UnsubscribedAt != null) return "Bu firma ileti almak istemiyor (listeden çıktı).";

            text = Fill(text, lead);
            if (text.Length > 160) return $"Firma bilgileri yazılınca mesaj {text.Length} karakter oldu; en fazla 160 olabilir.";
            if (!await limits.TryConsumeAsync(tenantId, UsageKind.Sms)) return QuotaSms;

            var result = await sms.Create(setting.ProviderName).SendAsync(setting, phone, text);

            db.SmsLogs.Add(new SmsLog
            {
                LeadId = lead.Id, ToPhone = phone, Message = text, IsSuccess = result.IsSuccess,
                ErrorMessage = result.IsSuccess ? null : Text.Cut(result.Message, 500)
            });

            if (result.IsSuccess) LeadStatuses.MarkContacted(lead, "SMS Gönderildi");
            else await limits.RefundAsync(tenantId, UsageKind.Sms);

            await db.SaveChangesAsync();
            return result.IsSuccess ? null : Text.Cut(result.Message, 300) ?? "SMS gönderilemedi.";
        }

        public static string Fill(string text, Lead lead) => text
            .Replace("{FirmaAdi}", lead.CompanyName)
            .Replace("{Telefon}", lead.Phone ?? "")
            .Replace("{Email}", lead.Email ?? "")
            .Replace("{Adres}", lead.Address ?? "")
            .Replace("{Il}", lead.City ?? "")
            .Replace("{Ilce}", lead.District ?? "");
    }
}
