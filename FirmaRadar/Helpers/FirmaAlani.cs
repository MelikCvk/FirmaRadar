using FirmaRadar.Models;

namespace FirmaRadar.Helpers
{
    /// <summary>
    /// Yöneticinin kendi firmalarını "hangi ürüne ihtiyacı var" diye ayırır. Ürün sektörden, eksik ise sitenin
    /// incelenmesinden (Services/SiteAnalizi.cs) bulunur. Emin olunmayan firma "elle" alanına düşer.
    /// </summary>
    public static class FirmaAlani
    {
        // Lead.SiteState değerleri; null: henüz bakılmadı
        public const string Tamam = "Ok", SiteYok = "NoSite", Belirsiz = "Unclear";

        // Lead.SiteFeatures içindeki işaretler
        public const string Qr = "qr", Menu = "menu", Randevu = "randevu";

        public record Alan(string Kod, string Ad);

        public static readonly Alan[] Hepsi =
        [
            new("qr-ikisiyok", "Sitesi ve QR menüsü yok"),
            new("qr-yok", "Sitesi var, QR menüsü yok"),
            new("randevu-ikisiyok", "Sitesi ve online randevusu yok"),
            new("randevu-yok", "Sitesi var, online randevusu yok"),
            new("diger-sitesiz", "Diğer sektörler: sitesi yok"),
            new("diger-siteli", "Diğer sektörler: sitesi var"),
            new("qr-var", "QR menüsü zaten var"),
            new("randevu-var", "Online randevusu zaten var"),
            new("elle", "Elle bakılacak"),
            new("bekliyor", "Sitesine bakılıyor")
        ];

        private static readonly string[] Yemek = ["restoran", "restaurant", "kafe", "cafe", "fast food", "pastane", "firin", "dondurma", "lokanta", "kebap", "doner", "pide", "burger", "pizza",
            "kahve", "coffee", "bistro", "bufe", "meyhane", "ocakbasi", "kahvalti", "waffle", "corba"];
        private static readonly string[] Randevulu = ["kuafor", "berber", "guzellik", "cilt bakim", "lazer", "spa ", "masaj", "nail", "manikur", "kas kirpik", "makyaj", "medikal estetik", "sac ekim", "dovme",
            "hamam", "zayiflama", "dis klini", "dis hekim", "agiz ve dis", "dental", "ozel klinik", "poliklinik", "fizyoterapi", "psikolog", "diyetisyen", "goz klini", "kbb", "kadin dogum", "ortopedi", "veteriner",
            "spor salonu", "fitness", "pilates", "yoga"];

        // Bunlar firmanın kendi sitesi sayılmaz
        private static readonly string[] SosyalAdresler = ["instagram.com", "facebook.com", "fb.com", "fb.me", "twitter.com", "x.com", "linktr.ee", "tiktok.com", "youtube.com", "wa.me", "whatsapp.com", "g.page",
            "goo.gl", "maps.google.com", "maps.app.goo.gl", "foursquare.com", "tripadvisor.com", "tripadvisor.com.tr", "yemeksepeti.com", "getir.com", "trendyol.com", "sahibinden.com", "linkedin.com"];

        /// <summary>WhatsAppMesajlari'ndaki konu kodu: "qrmenu", "randevu" ya da sektörü ikisine de uymuyorsa null.</summary>
        public static string? Urun(Lead x)
        {
            // Sektör yazılıysa yalnızca ona bakılır: "Kahve" adlı toptancı kafe sanılmasın
            var metin = " " + Text.Fold(string.IsNullOrWhiteSpace(x.Sector) ? x.CompanyName : x.Sector)!.Replace('/', ' ').Replace('-', ' ').Replace('&', ' ') + " ";
            if (metin.Contains("toptan") || metin.Contains("uretici") || metin.Contains("magaza")) return null;
            if (Yemek.Any(k => metin.Contains(" " + k))) return "qrmenu";
            return Randevulu.Any(k => metin.Contains(" " + k)) ? "randevu" : null;
        }

        public static bool SosyalMi(string? adres) => Uri.TryCreate(Text.SafeUrl(adres), UriKind.Absolute, out var u) &&
            SosyalAdresler.Any(h => u.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));

        /// <summary>Kendi sitesi var mı? Instagram ya da harita bağlantısı site sayılmaz.</summary>
        public static bool SitesiVar(Lead x) => Text.SafeUrl(x.Website) != "#" && x.SiteState != SiteYok && !SosyalMi(x.Website);

        public static bool Isaretli(Lead x, string isaret) => (x.SiteFeatures ?? "").Split(',').Contains(isaret);

        public static string Kod(Lead x)
        {
            var urun = Urun(x);
            var on = urun == "qrmenu" ? "qr" : urun;

            // Elle "var" denmiş firma sitesiz de olabilir (QR menüsü başka adrestedir)
            if (urun != null && Isaretli(x, urun == "qrmenu" ? Qr : Randevu)) return on + "-var";
            if (!SitesiVar(x)) return urun == null ? "diger-sitesiz" : on + "-ikisiyok";
            if (urun == null) return "diger-siteli";
            return x.SiteState switch { null => "bekliyor", Tamam => on + "-yok", _ => "elle" };
        }

        /// <summary>Alanın ürün tasarımı: logosu bu dosya olan mail şablonu.</summary>
        public static int? Tasarim(IEnumerable<MailTemplate> tasarimlar, string urun) =>
            tasarimlar.FirstOrDefault(x => x.LogoUrl != null && x.LogoUrl.EndsWith(urun == "qrmenu" ? "/mail/qrmenu.png" : "/mail/rendy.png"))?.Id;

        public static string Ad(string kod) => Hepsi.First(x => x.Kod == kod).Ad;

        /// <summary>Hazır mesaj yanlış şey söyleyebilir: ürün zaten var, siteye bakılamadı ya da sektöre uyan ürün yok.</summary>
        public static bool Dikkat(string kod) => kod is "elle" or "bekliyor" or "diger-siteli" || kod.EndsWith("-var");
    }
}
