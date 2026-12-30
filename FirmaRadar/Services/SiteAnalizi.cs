using System.Net;
using System.Text.RegularExpressions;
using FirmaRadar.Data;
using FirmaRadar.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Yöneticinin firmalarının sitesinde QR menü, menü sayfası ve online randevu arar. Kendiliğinden çalışır:
    /// bakılmamış (SiteState boş) firma kalmayana kadar sürer. Müşteri hesaplarının firmalarına bakmaz.
    /// </summary>
    public partial class SiteAnalizi(IServiceProvider services, DatabaseInitializer database, IHttpClientFactory http, ILogger<SiteAnalizi> logger) : BackgroundService
    {
        private const RegexOptions Ayar = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        [GeneratedRegex(@"<(script|style|noscript|svg)\b.*?</\1\s*>|<!--.*?-->", Ayar | RegexOptions.Singleline, 2000)]
        private static partial Regex Gereksiz();

        [GeneratedRegex(@"<[^>]*>", Ayar, 2000)]
        private static partial Regex Etiket();

        [GeneratedRegex(@"\s+", Ayar, 2000)]
        private static partial Regex Bosluk();

        [GeneratedRegex("""<a\b[^>]*?href\s*=\s*["']([^"']+)["'][^>]*>(.*?)</a\s*>""", Ayar | RegexOptions.Singleline, 2000)]
        private static partial Regex Baglanti();

        // Text.Fold'dan geçmiş (küçük, Türkçe harfsiz) yazıda aranır
        [GeneratedRegex(@"\b(?:qr|q r|karekod|kare kod|dijital|online)\W{0,3}(?:kodlu |kod )?menu", Ayar, 2000)]
        private static partial Regex QrYazi();

        [GeneratedRegex(@"\bonline randevu|\brandevu (?:al|olustur|talep|sistemi)|\brandevunuzu (?:al|olustur)|\bbook (?:now|online|an? appointment)", Ayar, 2000)]
        private static partial Regex RandevuYazi();

        [GeneratedRegex(@"yapim asamasinda|under construction|coming soon|domain is for sale|bu alan adi satilik|account (?:has been )?suspended|hesap askiya|default web ?site page|index of /", Ayar, 2000)]
        private static partial Regex BosSite();

        private static readonly string[] RandevuYerleri = ["rendy.com.tr", "kolayrandevu.com", "salonappy.com", "doktortakvimi.com", "calendly.com", "fresha.com", "simplybook.me", "treatwell.com", "booksy.com", "setmore.com"];
        private static readonly string[] MenuYerleri = ["finedinemenu.com", "menulux.com", "menumhazir.com", "qrmenu.cevikpos.com", "adisyo.com"];

        public record Bulgu(HashSet<string> Isaretler, bool Okunur, List<Uri> Sayfalar);

        /// <summary>Bir sayfanın içeriğine bakar. Okunur değilse (boş, kod ile çizilen ya da yapım aşamasında) yokluk iddia edilmez.</summary>
        public static Bulgu Bak(string html, Uri sayfa)
        {
            var isaret = new HashSet<string>();
            var gidilecek = new List<Uri>();
            var temiz = Gereksiz().Replace(html, " ");
            string Duz(string x) => Text.Fold(Bosluk().Replace(WebUtility.HtmlDecode(Etiket().Replace(x, " ")), " ").Trim()) ?? "";
            var yazi = Duz(temiz);

            if (QrYazi().IsMatch(yazi)) isaret.Add(FirmaAlani.Qr);

            foreach (Match m in Baglanti().Matches(temiz))
            {
                if (!Uri.TryCreate(sayfa, WebUtility.HtmlDecode(m.Groups[1].Value).Trim(), out var u) || u.Scheme is not ("http" or "https")) continue;
                var ad = Duz(m.Groups[2].Value);
                var yol = Text.Fold(Uri.UnescapeDataString(u.AbsolutePath + u.Fragment)) ?? "";
                bool Yer(string[] liste) => liste.Any(h => u.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
                var kendi = EmailFinder.SameSite(u.Host, sayfa.Host);
                var ilk = u.Host.Split('.')[0].ToLowerInvariant();

                if (Yer(MenuYerleri) || ilk is "menu" or "qr" or "qrmenu" || yol.Contains("qrmenu") || yol.Contains("qr-menu") || !kendi && ad.Contains("menu") && !FirmaAlani.SosyalMi(u.AbsoluteUri))
                    isaret.Add(FirmaAlani.Qr);
                else if (kendi && (ad is "menu" or "menumuz" or "menuler" || ad.StartsWith("menuyu ") || Regex.IsMatch(yol, @"[/#-](?:menu|menumuz|menuler)(?:[/.\-]|$)")))
                {
                    isaret.Add(FirmaAlani.Menu);
                    if (u.AbsolutePath != sayfa.AbsolutePath && !yol.EndsWith(".pdf")) gidilecek.Add(u);
                }

                // "Randevu için arayın" telefon ya da WhatsApp bağlantısıdır; online randevu sayılmaz
                if (Yer(RandevuYerleri) || !FirmaAlani.SosyalMi(u.AbsoluteUri) && (yol.Contains("randevu") || yol.Contains("appointment") || RandevuYazi().IsMatch(ad)))
                    isaret.Add(FirmaAlani.Randevu);
            }

            return new(isaret, yazi.Length >= 150 && !(yazi.Length < 1500 && BosSite().IsMatch(yazi)), gidilecek);
        }

        private readonly SemaphoreSlim _wake = new(0, 1);

        public void Wake()
        {
            try { _wake.Release(); }
            catch (SemaphoreFullException) { }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    while (await database.EnsureReadyAsync() && await RunBatchAsync(stoppingToken) > 0) { }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Site incelemesi durdu, yeniden denenecek");
                }

                try { await _wake.WaitAsync(TimeSpan.FromMinutes(1), stoppingToken); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task<int> RunBatchAsync(CancellationToken ct)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var leads = await db.Leads.AsNoTracking().Where(x => x.TenantId == null && x.SiteState == null && x.Website != null && x.Website != "")
                .OrderByDescending(x => x.Id).Take(6).Select(x => new { x.Id, x.Website }).ToListAsync(ct);

            var results = await Task.WhenAll(leads.Select(async x => (x.Id, x.Website, Sonuc: await IncelAsync(x.Website!, x.Id, ct))));

            // Bu sırada adres değiştiyse ya da alan elle seçildiyse sonuç yazılmaz
            foreach (var (id, website, (state, features)) in results)
                await db.Leads.Where(x => x.Id == id && x.Website == website && x.SiteState == null).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.SiteState, state).SetProperty(x => x.SiteFeatures, features).SetProperty(x => x.SiteCheckedAt, DateTime.Now), ct);

            return results.Length;
        }

        private async Task<(string State, string? Features)> IncelAsync(string website, int id, CancellationToken ct)
        {
            if (FirmaAlani.SosyalMi(website)) return (FirmaAlani.SiteYok, null);

            try
            {
                var client = http.CreateClient(EmailFinder.ClientName);
                var (home, html) = await EmailFinder.HomeAsync(client, website, ct);
                var ana = Bak(html, home);

                foreach (var sayfa in ana.Sayfalar.Distinct().Take(2))
                {
                    try { ana.Isaretler.UnionWith(Bak(await EmailFinder.GetAsync(client, sayfa, ct), sayfa).Isaretler); }
                    catch (HttpRequestException) { }
                }

                var bulunan = ana.Isaretler.Count == 0 ? null : string.Join(',', ana.Isaretler.Order());
                return (ana.Okunur || ana.Isaretler.Contains(FirmaAlani.Qr) || ana.Isaretler.Contains(FirmaAlani.Randevu) ? FirmaAlani.Tamam : FirmaAlani.Belirsiz, bulunan);
            }
            catch (HttpRequestException) { return (FirmaAlani.Belirsiz, null); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Firma sitesi incelenemedi (firma {Id})", id);
                return (FirmaAlani.Belirsiz, null);
            }
        }
    }
}
