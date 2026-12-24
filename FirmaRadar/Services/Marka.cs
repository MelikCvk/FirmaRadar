using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using FirmaRadar.Helpers;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Ürün adı, logo, renk ve yazı tipi: Yönetim → Marka. Bütün ekranlar, simgeler, paylaşım görseli ve güncelleme sayfası buradan beslenir.
    /// Görsel takımını yönetim ekranındaki betik (js/marka.js) logodan üretir; App_Data/marka içinde durur, yoksa uygulamadaki varsayılanlar kullanılır.
    /// </summary>
    public class Marka(SiteSettings ayar, AppPaths yollar, ILogger<Marka> kayit)
    {
        public const string VarsayilanRenk = "#1D9E75";

        /// <summary>Uygulamayla gelen logo değişince artırılır; tarayıcılar eskisini saklamasın.</summary>
        public const int VarsayilanSurum = 2;

        public static readonly Dictionary<string, string> Yazilar = new()
        {
            ["Inter"] = "Inter", ["Manrope"] = "Manrope", ["Jakarta"] = "Plus Jakarta Sans"
        };

        /// <summary>Üretilen dosyalar ve ölçüleri; başka ad ya da ölçü kabul edilmez.</summary>
        public static readonly Dictionary<string, (int En, int Boy)> Gorseller = new(StringComparer.Ordinal)
        {
            ["logo.png"] = (512, 512),
            ["firmaradar-48.png"] = (48, 48),
            ["firmaradar-192.png"] = (192, 192),
            ["firmaradar-512.png"] = (512, 512),
            ["firmaradar-maskable.png"] = (512, 512),
            ["firmaradar-apple.png"] = (180, 180),
            ["paylasim.png"] = (1200, 630)
        };

        static Marka()
        {
            foreach (var (_, adres) in Uygulama.AcilisGorselleri)
            {
                var ad = Path.GetFileName(adres);
                var olcu = Regex.Match(ad, @"(\d+)x(\d+)");
                Gorseller[ad] = (int.Parse(olcu.Groups[1].Value), int.Parse(olcu.Groups[2].Value));
            }
        }

        private string Klasor => Path.Combine(yollar.Root, "marka");
        private volatile HashSet<string>? _var;
        private string _surum = "0";

        private HashSet<string> Var
        {
            get
            {
                if (_var is { } v) return v;
                var dosyalar = Directory.Exists(Klasor) ? new DirectoryInfo(Klasor).GetFiles("*.png") : [];
                _surum = dosyalar.Length == 0 ? "0" : dosyalar.Max(x => x.LastWriteTimeUtc.Ticks / TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture);
                return _var = dosyalar.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
            }
        }

        public string Ad => ayar["MarkaAdi"];
        public string Slogan => ayar["Slogan"];
        public string Renk => Regex.IsMatch(ayar["Renk"], "^#[0-9a-fA-F]{6}$") ? ayar["Renk"] : VarsayilanRenk;
        public string YaziTipi => Yazilar.GetValueOrDefault(ayar["YaziTipi"], "Inter");
        public bool LogoYuklu => Var.Contains("logo.png");

        /// <summary>Simgeler panelden üretilmiş mi? Logo yüklenmese de renk değişince üretilir.</summary>
        public bool SimgeUretildi => Var.Contains("firmaradar-48.png");

        /// <summary>Menüde ve küçük alanlarda görünen simge.</summary>
        public string Simge => Var.Contains("firmaradar-192.png") ? Adres("firmaradar-192.png") : $"/uygulama/simge.svg?v={VarsayilanSurum}";

        /// <summary>Panelden yüklenmişse onun, yoksa uygulamadaki varsayılanın adresi.</summary>
        public string Adres(string dosya) => Var.Contains(dosya) ? $"/marka/{dosya}?v={_surum}"
            : $"/uygulama/{dosya}?v={VarsayilanSurum}";

        public string AcilisAdresi(string varsayilan)
        {
            var dosya = Path.GetFileName(varsayilan);
            return Var.Contains(dosya) ? $"/marka/{dosya}?v={_surum}" : $"{varsayilan}?v={VarsayilanSurum}";
        }

        /// <summary>Yüklenmiş görselin diskteki yolu; ad listede yoksa ya da dosya yoksa null.</summary>
        public string? DiskYolu(string dosya) => Var.Contains(dosya) ? Path.Combine(Klasor, dosya) : null;

        private static (int R, int G, int B) Ayir(string renk) =>
            (Convert.ToInt32(renk[1..3], 16), Convert.ToInt32(renk[3..5], 16), Convert.ToInt32(renk[5..7], 16));

        /// <summary>Beyaz yazının bu renk üstündeki okunurluğu (WCAG karşıtlık oranı).</summary>
        public static double BeyazKarsitlik(string renk)
        {
            static double K(int c) { var x = c / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
            var (r, g, b) = Ayir(renk);
            return 1.05 / (.2126 * K(r) + .7152 * K(g) + .0722 * K(b) + .05);
        }

        /// <summary>Sayfa başına konan renk ve yazı tipi değişkenleri.</summary>
        public string Degiskenler
        {
            get
            {
                var (r, g, b) = Ayir(Renk);
                var koyu = Renk.Equals(VarsayilanRenk, StringComparison.OrdinalIgnoreCase) ? "#0F6E56" : $"#{r * 68 / 100:X2}{g * 68 / 100:X2}{b * 68 / 100:X2}";
                int A(int c) => 255 - (255 - c) * 13 / 100;
                int P(int c) => 255 - (255 - c) * 62 / 100;
                return $":root{{--marka:{Renk};--marka-koyu:{koyu};--marka-acik:#{A(r):X2}{A(g):X2}{A(b):X2};--marka-parlak:#{P(r):X2}{P(g):X2}{P(b):X2};--marka-rgb:{r},{g},{b};--yazi:\"{YaziTipi}\"}}";
            }
        }

        /// <summary>Betiğin ürettiği görselleri denetler ve yazar. Hata metni döner; sorun yoksa null.</summary>
        public async Task<string?> GorselleriKaydetAsync(IReadOnlyList<IFormFile> dosyalar)
        {
            if (dosyalar.Count == 0) return null;

            var icerik = new Dictionary<string, byte[]>();
            foreach (var d in dosyalar)
            {
                var ad = Path.GetFileName(d.FileName);
                if (!Gorseller.TryGetValue(ad, out var olcu) || d.Length is < 57 or > 3_000_000) return "Logo görselleri geçersiz. Sayfayı yenileyip yeniden deneyin.";

                using var m = new MemoryStream();
                await d.CopyToAsync(m);
                var b = m.ToArray();
                // Dosya türü adından değil içeriğinden anlaşılır
                if (!b.AsSpan(0, 8).SequenceEqual<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ||
                    BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(16)) != olcu.En || BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(20)) != olcu.Boy)
                    return "Logo görselleri geçersiz. Sayfayı yenileyip yeniden deneyin.";
                icerik[ad] = b;
            }

            Directory.CreateDirectory(Klasor);
            foreach (var (ad, b) in icerik)
                await File.WriteAllBytesAsync(Path.Combine(Klasor, ad), b);
            _var = null;
            return null;
        }

        /// <summary>Uygulamayla gelen logoya döner.</summary>
        public void Sifirla()
        {
            foreach (var ad in Gorseller.Keys)
                File.Delete(Path.Combine(Klasor, ad));
            _var = null;
        }

        /// <summary>
        /// Yayın sırasında görünen sayfa. Uygulama o an kapalı olduğundan logo sayfanın içine gömülür;
        /// yayın iş akışı App_Data/bakim.htm dosyasını app_offline.htm olarak kullanır.
        /// </summary>
        public string GuncellemeSayfasi(string kok)
        {
            var logo = DiskYolu("firmaradar-192.png") is { } yol
                ? "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(yol))
                : "data:image/svg+xml;base64," + Convert.ToBase64String(File.ReadAllBytes(Path.Combine(kok, "uygulama", "simge.svg")));
            string E(string s) => WebUtility.HtmlEncode(s);
            return $$$"""
                <!DOCTYPE html>
                <html lang="tr">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
                <meta name="robots" content="noindex">
                <meta name="theme-color" content="#10151C">
                <meta http-equiv="refresh" content="10">
                <title>{{{E(ayar["BakimBaslik"])}}} · {{{E(Ad)}}}</title>
                <style>
                html,body{height:100%;margin:0}
                body{display:grid;place-items:center;padding:24px;box-sizing:border-box;text-align:center;color:#fff;background:#10151C;font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif;-webkit-font-smoothing:antialiased}
                main{max-width:30rem}
                img{width:72px;height:72px}
                strong{display:block;margin:12px 0 28px;font-size:1.15rem}
                h1{margin:0;font-size:clamp(1.6rem,1.1rem + 2.4vw,2.4rem);line-height:1.2;letter-spacing:-.02em}
                p{margin:12px 0 0;color:#b5b5bc;font-size:1.05rem;line-height:1.6}
                i{display:block;width:120px;height:3px;margin:28px auto 0;border-radius:3px;overflow:hidden;background:#2a3543}
                i::after{content:"";display:block;width:40%;height:100%;border-radius:3px;background:{{{Renk}}};animation:g 1.4s ease-in-out infinite alternate}
                @keyframes g{to{transform:translateX(150%)}}
                @media(prefers-reduced-motion:reduce){i::after{animation:none}}
                footer{position:fixed;left:0;right:0;bottom:calc(24px + env(safe-area-inset-bottom));font-size:13px;color:#b5b5bc}
                footer b{color:#fff}
                </style>
                </head>
                <body>
                <main><img src="{{{logo}}}" alt=""><strong>{{{E(Ad)}}}</strong><h1>{{{E(ayar["BakimBaslik"])}}}</h1><p>{{{E(ayar["BakimMetin"])}}}</p><i></i></main>
                <footer>Bir <b>ÇevikPOS</b> ürünüdür</footer>
                </body>
                </html>
                """;
        }

        public void GuncellemeSayfasiniYaz(string kok)
        {
            try { File.WriteAllText(Path.Combine(yollar.Root, "bakim.htm"), GuncellemeSayfasi(kok)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { kayit.LogError(ex, "Güncelleme sayfası yazılamadı"); }
        }
    }
}
