using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>Yönetim → Site Ayarları. Ekranda boş bırakılanlar için App_Data/ayarlar.json değeri geçerlidir.</summary>
    public class SiteSettings(IServiceProvider services, IConfiguration configuration, SecretProtector secrets)
    {
        public sealed record Field(string Key, string Label, string Group, bool Secret = false, bool Flag = false, bool Long = false, string? Help = null, string Page = "ayarlar", int Max = 300);

        public static readonly Field[] Fields =
        [
            new("DestekEposta", "Destek e-postası", "Firma bilgileri", Help: "Giriş, tanıtım ve yasal sayfalarda görünür. Demo talepleri buraya bildirilir."),
            new("Unvan", "Ticari unvan", "Firma bilgileri", Help: "Yasal sayfalarda satıcı olarak yazılır."),
            new("Adres", "Adres", "Firma bilgileri"),
            new("Telefon", "Telefon", "Firma bilgileri"),
            new("Vergi", "Vergi dairesi ve no", "Firma bilgileri"),
            new("KayitAcik", "Yeni müşteri kaydı açık", "Site", Flag: true),
            new("Bakim", "Bakım modu (müşteriler panele giremez)", "Site", Flag: true),
            new("WhatsApp", "WhatsApp numarası", "Firma bilgileri", Help: "Örnek: 905321112233. Doluysa sitede ve pakette \"WhatsApp'tan yazın\" düğmesi çıkar; boşsa talep formu kullanılır."),
            new("GoogleKey", "Google Places anahtarı", "Firma arama", Secret: true),
            new("GoogleSinir", "Aylık en fazla Google isteği", "Firma arama", Max: 7, Help: "Bütün sitenin toplamı; dolunca arama ay sonuna kadar kendiliğinden durur. Google ayda 1.000 isteği ücretsiz verir, 1.000 üstüne çıkarırsanız ücret alınabilir. 60 firmalık arama 3 istektir."),
            new("GoogleMusteriSinir", "Bunun en fazla kaçını müşteriler kullanabilir", "Firma arama", Max: 7, Help: "Bütün müşterilerin aylık toplamı. Dolunca müşteri araması ay başına kadar durur, sizinki sürer. Paket sattıkça yükseltin."),
            new("GoogleGirisId", "Client ID", "Google ile giriş", Help: "“.apps.googleusercontent.com” ile biter. İki alan da doluysa giriş ve kayıt ekranında Google düğmesi çıkar."),
            new("GoogleGirisGizli", "Client secret", "Google ile giriş", Secret: true),
            new("SmtpHost", "SMTP sunucusu", "Sistem maili", Help: "Yönetici olarak gönderdiğiniz tanıtım mailleri, şifre sıfırlama ve bildirimler bu hesaptan gider. Müşteriler kendi hesabını kullanır."),
            new("SmtpPort", "SMTP portu", "Sistem maili", Help: "587 veya 465"),
            new("SmtpAdres", "Gönderen e-posta", "Sistem maili"),
            new("SmtpSifre", "Mail şifresi", "Sistem maili", Secret: true),
            new("SmtpGonderen", "Gönderen adı", "Sistem maili", Help: "Boşsa marka adı yazılır."),
            new("HavaleBanka", "Banka", "Havale / EFT", Help: "IBAN ve alıcı adı girilince müşteri Paketim ekranından havale ile sipariş verebilir; siz Yönetim'de tek tıkla onaylarsınız."),
            new("HavaleAlici", "Alıcı adı", "Havale / EFT"),
            new("HavaleIban", "IBAN", "Havale / EFT"),
            new("PaytrNo", "Mağaza no", "PayTR ödeme", Help: "PayTR panelindeki Bildirim URL alanına sitenizin /odeme/bildirim adresini yazın."),
            new("PaytrKey", "Mağaza parolası (merchant key)", "PayTR ödeme", Secret: true),
            new("PaytrSalt", "Mağaza gizli anahtarı (merchant salt)", "PayTR ödeme", Secret: true),
            new("PaytrTest", "Test modu (gerçek para çekilmez)", "PayTR ödeme", Flag: true),

            new("MarkaAdi", "Ürün adı", "Marka", Page: "marka", Max: 40),
            new("Slogan", "Kısa slogan", "Marka", Page: "marka", Max: 60, Help: "Uygulama açılırken ve paylaşım görselinde görünür."),
            new("Renk", "Ana renk", "Marka", Page: "marka", Max: 7),
            new("YaziTipi", "Yazı tipi", "Marka", Page: "marka", Max: 20),
            new("BakimBaslik", "Başlık", "Güncelleme ekranı", Page: "marka", Max: 80),
            new("BakimMetin", "Açıklama", "Güncelleme ekranı", Page: "marka", Max: 240),

            new("Duyuru", "Üst duyuru", "Karşılama", Page: "icerik", Max: 160, Help: "Boşsa görünmez. Yalnızca gerçekten geçerli bir kampanya ya da haber yazın."),
            new("HeroBaslik", "Ana başlık", "Karşılama", Page: "icerik", Max: 80),
            new("HeroMetin", "Açıklama", "Karşılama", Page: "icerik", Long: true, Max: 300),
            new("EkranAcik", "Ekran görüntüleri görünsün", "Ekranlar", Flag: true, Page: "icerik"),
            new("EkranBaslik", "Başlık", "Ekranlar", Page: "icerik", Max: 100),
            new("AdimAcik", "Nasıl çalışır görünsün", "Nasıl çalışır", Flag: true, Page: "icerik"),
            new("AdimBaslik", "Başlık", "Nasıl çalışır", Page: "icerik", Max: 100),
            new("Adimlar", "Adımlar", "Nasıl çalışır", Long: true, Page: "icerik", Max: 3000, Help: "Her satır bir adım: Başlık | Açıklama"),
            new("OzellikAcik", "Özellikler görünsün", "Özellikler", Flag: true, Page: "icerik"),
            new("OzellikBaslik", "Başlık", "Özellikler", Page: "icerik", Max: 100),
            new("Ozellikler", "Özellikler", "Özellikler", Long: true, Page: "icerik", Max: 5000, Help: "Her satır bir özellik: Başlık | Açıklama"),
            new("FiyatBaslik", "Başlık", "Fiyatlar", Page: "icerik", Max: 100, Help: "Fiyatlar ve sınırlar Yönetim ekranındaki paketlerden gelir."),
            new("FiyatNot", "Alt not", "Fiyatlar", Page: "icerik"),
            new("SssAcik", "Sık sorulanlar görünsün", "Sık sorulanlar", Flag: true, Page: "icerik"),
            new("Sss", "Sorular", "Sık sorulanlar", Long: true, Page: "icerik", Max: 8000, Help: "Her satır bir soru: Soru | Cevap"),
            new("DemoBaslik", "Başlık", "Bize ulaşın", Page: "icerik", Max: 100),
            new("DemoMetin", "Açıklama", "Bize ulaşın", Page: "icerik"),
            new("SeoBaslik", "Google başlığı", "Google ve paylaşım", Page: "icerik", Max: 70),
            new("SeoAciklama", "Google açıklaması", "Google ve paylaşım", Page: "icerik", Long: true, Max: 170),
            new("SearchConsole", "Search Console doğrulama kodu", "Google ve paylaşım", Page: "icerik", Max: 120, Help: "Google'ın verdiği etiketin content değeri.")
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
            "GoogleSinir" => $"{GoogleQuota.Default}",
            "GoogleMusteriSinir" => $"{GoogleQuota.CustomerDefault}",
            "SmtpPort" => "587",
            "MarkaAdi" => "FirmaRadar",
            "Slogan" => "Yeni müşterin radarında",
            "Renk" => Marka.VarsayilanRenk,
            "YaziTipi" => "Inter",
            "BakimBaslik" => "Site birkaç saniyeliğine güncelleniyor",
            "BakimMetin" => "Sayfa kendiliğinden yenilenecek. Lütfen bekleyin.",
            "HeroBaslik" => "Yeni müşterin radarında.",
            "HeroMetin" => "Sektörü ve ilçeyi seç. Firmaların telefonu, sitesi ve e-postası listene düşsün; mail ve SMS'ini aynı yerden gönder.",
            "EkranAcik" or "AdimAcik" or "OzellikAcik" or "SssAcik" => "1",
            "EkranBaslik" => "Aramadan satışa tek panel",
            "AdimBaslik" => "Üç adımda ilk listen hazır",
            "Adimlar" => $"Ara | {Helpers.SectorOptions.All.Sum(x => x.Names.Length)} hazır sektörden seç ya da kendin yaz. Birkaç ilçeyi birlikte tarat.\nKaydet | Beğendiğin firmalar listene geçer. Sitesi olanların e-postası arka planda aranır.\nUlaş | Şablonunu seç, mail veya SMS gönder. Kim döndü, kim müşteri oldu aynı ekranda.",
            "OzellikBaslik" => "Satışı hızlandıran ayrıntılar",
            "Ozellikler" => "Kendi hesabından gönderim | Mail kendi adresinden, SMS kendi onaylı başlığından gider. Netgsm, İleti Merkezi, Verimor ve Mutlucell desteklenir.\nAynı firmaya iki kez gitmez | İletiyi almış ya da listeden çıkmış firma kendiliğinden atlanır.\nHer firmanın durumu belli | Aranacak, teklif verildi, müşteri oldu: kimde kaldığını unutmazsın.\nListe senindir | Kayıtlı firmalarını istediğin an Excel'e aktar.",
            "FiyatBaslik" => "Denemek ücretsiz, paketler net",
            "FiyatNot" => "SMS ücreti kendi SMS sağlayıcına aittir. Paketler kendiliğinden yenilenmez, kartından habersiz çekim yapılmaz.",
            "Sss" => "Firma bilgileri nereden geliyor? | Google Haritalar aramasından. E-posta ise firmanın kendi sitesinde herkese açık yazıyorsa bulunur; her firmada bulunmaz.\nHerkese ileti gönderebilir miyim? | Ticari ileti kuralları (İYS ve KVKK) gönderen firma için geçerlidir. İzin gereken durumlarda göndermeden önce izin almalısın. Her mailde listeden çıkma bağlantısı bulunur.\nDeneme bitince verim silinir mi? | Hayır. Panel kapanır, paket alınca kaldığın yerden devam edersin.\nTelefondan kullanabilir miyim? | Evet. Telefonunun ana ekranına ekleyip uygulama gibi açabilirsin.",
            "DemoBaslik" => "Uğraşmak istemiyorsan biz gösterelim",
            "DemoMetin" => "Numaranı bırak, seni arayıp kendi sektöründe birkaç örnek arama yapalım.",
            "SeoBaslik" => "FirmaRadar · Firma bulma ve müşteri takip programı",
            "SeoAciklama" => "Sektör ve ilçe seç; firmaları telefon, site ve e-postasıyla listele, mail ve SMS ile ulaş, satışını tek panelden takip et. 14 gün ücretsiz dene.",
            _ => ""
        };

        public string SupportEmail => this["DestekEposta"];
        public string GoogleKey => this["GoogleKey"];
        public bool RegistrationOpen => this["KayitAcik"] == "1";
        public bool Maintenance => this["Bakim"] == "1";
        public bool HavaleHazir => this["HavaleIban"] != "" && this["HavaleAlici"] != "";
        /// <summary>Müşteri paketi kendisi satın alabiliyor mu?</summary>
        public bool SatisAcik => PaytrReady || HavaleHazir;
        /// <summary>wa.me bağlantısı; numara yoksa null.</summary>
        public string? WhatsAppAdresi => Helpers.Text.WhatsApp(this["WhatsApp"]);

        /// <summary>"Başlık | Açıklama" satırlarını ayırır.</summary>
        public List<(string Baslik, string Metin)> Satirlar(string key) =>
            this[key].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.Split('|', 2, StringSplitOptions.TrimEntries)).Select(x => (x[0], x.Length > 1 ? x[1] : "")).ToList();

        public bool PaytrReady => this["PaytrNo"] != "" && this["PaytrKey"] != "" && this["PaytrSalt"] != "";

        /// <summary>Sistem maili tanımlı değilse null.</summary>
        public TenantMailSetting? SystemMail => this["SmtpHost"] == "" || this["SmtpAdres"] == "" || this["SmtpSifre"] == "" ? null : new TenantMailSetting
        {
            SmtpHost = this["SmtpHost"],
            SmtpPort = int.TryParse(this["SmtpPort"], out var p) ? p : 587,
            MailAddress = this["SmtpAdres"],
            MailPassword = this["SmtpSifre"],
            SenderName = this["SmtpGonderen"] != "" ? this["SmtpGonderen"] : this["MarkaAdi"]
        };

        /// <summary>Yöneticinin mail ayarı ekranı için; eksik alanlar boş gelir.</summary>
        public TenantMailSetting MailForm => new()
        {
            SmtpHost = this["SmtpHost"],
            SmtpPort = int.TryParse(this["SmtpPort"], out var p) ? p : 587,
            MailAddress = this["SmtpAdres"],
            MailPassword = this["SmtpSifre"],
            SenderName = this["SmtpGonderen"]
        };

        public Task SaveMailAsync(AppDbContext db, string host, int port, string address, string password, string name) =>
            SaveAsync(db, new Dictionary<string, string> { ["SmtpHost"] = host, ["SmtpPort"] = $"{port}", ["SmtpAdres"] = address, ["SmtpSifre"] = password, ["SmtpGonderen"] = name }, prefix: "Smtp");

        public async Task SaveAsync(AppDbContext db, IReadOnlyDictionary<string, string> input, string page = "ayarlar", string prefix = "")
        {
            var rows = await db.SystemSettings.ToDictionaryAsync(x => x.Key);

            foreach (var field in Fields.Where(x => x.Page == page && x.Key.StartsWith(prefix, StringComparison.Ordinal)))
            {
                var value = field.Flag ? (input.ContainsKey(field.Key) ? "1" : "0") : Helpers.Text.Cut(input.GetValueOrDefault(field.Key, "").Trim().Replace("\r", ""), field.Max) ?? "";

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
