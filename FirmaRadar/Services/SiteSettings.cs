using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>Yönetim → Site Ayarları. Ekranda boş bırakılanlar için App_Data/ayarlar.json değeri geçerlidir.</summary>
    public class SiteSettings(IServiceProvider services, IConfiguration configuration, SecretProtector secrets)
    {
        public sealed record Field(string Key, string Label, string Group, bool Secret = false, bool Flag = false, bool Long = false, string? Help = null);

        public static readonly Field[] Fields =
        [
            new("DestekEposta", "Destek e-postası", "Firma bilgileri", Help: "Giriş, tanıtım ve yasal sayfalarda görünür. Demo talepleri buraya bildirilir."),
            new("Unvan", "Ticari unvan", "Firma bilgileri", Help: "Yasal sayfalarda satıcı olarak yazılır."),
            new("Adres", "Adres", "Firma bilgileri"),
            new("Telefon", "Telefon", "Firma bilgileri"),
            new("Vergi", "Vergi dairesi ve no", "Firma bilgileri"),
            new("KayitAcik", "Yeni müşteri kaydı açık", "Site", Flag: true),
            new("Bakim", "Bakım modu (müşteriler panele giremez)", "Site", Flag: true),
            new("GoogleKey", "Google Places anahtarı", "Firma arama", Secret: true),
            new("SmtpHost", "SMTP sunucusu", "Sistem maili", Help: "Şifre sıfırlama ve demo bildirimi için. Müşterilerin mail ayarından bağımsızdır."),
            new("SmtpPort", "SMTP portu", "Sistem maili", Help: "587 veya 465"),
            new("SmtpAdres", "Gönderen e-posta", "Sistem maili"),
            new("SmtpSifre", "Mail şifresi", "Sistem maili", Secret: true),
            new("PaytrNo", "Mağaza no", "PayTR ödeme", Help: "PayTR panelindeki Bildirim URL alanına sitenizin /Billing/Callback adresini yazın."),
            new("PaytrKey", "Mağaza parolası (merchant key)", "PayTR ödeme", Secret: true),
            new("PaytrSalt", "Mağaza gizli anahtarı (merchant salt)", "PayTR ödeme", Secret: true),
            new("PaytrTest", "Test modu (gerçek para çekilmez)", "PayTR ödeme", Flag: true)
        ];

        private volatile Dictionary<string, string>? _values;

        private Dictionary<string, string> Values
        {
            get
            {
                if (_values is { } v)
                    return v;

                using var scope = services.CreateScope();
                var secretKeys = Fields.Where(x => x.Secret).Select(x => x.Key).ToHashSet();
                return _values = scope.ServiceProvider.GetRequiredService<AppDbContext>().SystemSettings.AsNoTracking().ToList()
                    .ToDictionary(x => x.Key, x => secretKeys.Contains(x.Key) ? secrets.Unprotect(x.Value) : x.Value);
            }
        }

        public string this[string key] => Values.GetValueOrDefault(key, "") is { Length: > 0 } v ? v : Fallback(key);

        private string Fallback(string key) => key switch
        {
            "DestekEposta" => configuration["Site:DestekEposta"] ?? "",
            "GoogleKey" => configuration["GoogleApi:ApiKey"] ?? "",
            "KayitAcik" => configuration.GetValue("Site:KayitAcik", true) ? "1" : "0",
            "SmtpPort" => "587",
            _ => ""
        };

        public string SupportEmail => this["DestekEposta"];
        public string GoogleKey => this["GoogleKey"];
        public bool RegistrationOpen => this["KayitAcik"] == "1";
        public bool Maintenance => this["Bakim"] == "1";
        public bool PaytrReady => this["PaytrNo"] != "" && this["PaytrKey"] != "" && this["PaytrSalt"] != "";

        /// <summary>Sistem maili tanımlı değilse null.</summary>
        public TenantMailSetting? SystemMail => this["SmtpHost"] == "" || this["SmtpAdres"] == "" || this["SmtpSifre"] == "" ? null : new TenantMailSetting
        {
            SmtpHost = this["SmtpHost"],
            SmtpPort = int.TryParse(this["SmtpPort"], out var p) ? p : 587,
            MailAddress = this["SmtpAdres"],
            MailPassword = this["SmtpSifre"],
            SenderName = "FirmaRadar"
        };

        public async Task SaveAsync(AppDbContext db, IReadOnlyDictionary<string, string> input)
        {
            var rows = await db.SystemSettings.ToDictionaryAsync(x => x.Key);

            foreach (var field in Fields)
            {
                var value = field.Flag ? (input.ContainsKey(field.Key) ? "1" : "0") : input.GetValueOrDefault(field.Key, "").Trim();

                // Boş bırakılan gizli alan kayıtlı olanı silmez
                if (field.Secret && value == "")
                    continue;

                if (!rows.TryGetValue(field.Key, out var row))
                    db.SystemSettings.Add(row = new SystemSetting { Key = field.Key });

                row.Value = field.Secret ? secrets.Protect(value) : value;
            }

            await db.SaveChangesAsync();
            _values = null;
        }
    }
}
