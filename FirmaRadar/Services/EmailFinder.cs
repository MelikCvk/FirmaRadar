using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FirmaRadar.Helpers;

namespace FirmaRadar.Services
{
    /// <summary>Firmanın ana sayfasında ve iletişim sayfasında yazan e-posta adresini bulur.</summary>
    public partial class EmailFinder(IHttpClientFactory http)
    {
        public const string ClientName = "firma-siteleri";
        private const int MaxBytes = 2_000_000;

        private static readonly string[] ContactPaths = ["/iletisim", "/contact"];

        // Öncesinde harf varsa (ör. "güvenlik@") adresin yarısı alınmaz: başka birine mail gitmesindense adres yok sayılır
        [GeneratedRegex(@"(?<![\p{L}\p{N}._%+\-])[a-z0-9][a-z0-9._%+\-]{0,63}@(?:[a-z0-9](?:[a-z0-9\-]{0,62})\.)+[a-z]{2,15}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
        private static partial Regex EmailRegex();

        [GeneratedRegex("""href\s*=\s*["']([^"'#]+)["']""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
        private static partial Regex HrefRegex();

        [GeneratedRegex("""(?:data-cfemail=["']|/cdn-cgi/l/email-protection#)([0-9a-f]{6,200})""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
        private static partial Regex CloudflareRegex();

        [GeneratedRegex(@"\s{0,3}[\[\(\{]\s?(?:at|et|@)\s?[\]\)\}]\s{0,3}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
        private static partial Regex HiddenAtRegex();

        [GeneratedRegex(@"\s{0,3}[\[\(\{]\s?(?:dot|nokta)\s?[\]\)\}]\s{0,3}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)]
        private static partial Regex HiddenDotRegex();

        /// <summary>Bulunan adres; yoksa null. Siteye hiç ulaşılamazsa HttpRequestException fırlatır.</summary>
        public async Task<string?> FindAsync(string website, CancellationToken ct)
        {
            var client = http.CreateClient(ClientName);
            var (home, html) = await HomeAsync(client, website, ct);
            var found = Pick(html, home.Host);

            if (found != null)
                return found;

            foreach (var page in ContactPages(html, home).Take(5))
            {
                try { found = Pick(await GetAsync(client, page, ct), home.Host); }
                catch (HttpRequestException) { continue; }

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>Ana sayfa ve açıldığı adres. Ulaşılamazsa HttpRequestException fırlatır.</summary>
        internal static async Task<(Uri Home, string Html)> HomeAsync(HttpClient client, string website, CancellationToken ct)
        {
            var url = Text.SafeUrl(website);

            if (url == "#")
                throw new HttpRequestException("Geçersiz adres.");

            var home = new Uri(url);
            try { return (home, await GetAsync(client, home, ct)); }
            catch (HttpRequestException) when (!ct.IsCancellationRequested)
            {
                // Küçük işletme sitelerinin sertifikası sık bozulur: diğer protokolle bir kez daha denenir
                home = new UriBuilder(home) { Scheme = home.Scheme == "https" ? "http" : "https", Port = -1 }.Uri;
                return (home, await GetAsync(client, home, ct));
            }
        }

        internal static async Task<string> GetAsync(HttpClient client, Uri url, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(12));

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (compatible; FirmaRadar/1.0)");
                request.Headers.Accept.ParseAdd("text/html");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
                response.EnsureSuccessStatusCode();

                if (response.Content.Headers.ContentType?.MediaType is { } type && !type.StartsWith("text/") && !type.Contains("html"))
                    return "";

                await using var stream = await response.Content.ReadAsStreamAsync(limit.Token);
                var buffer = new byte[MaxBytes];
                var length = await stream.ReadAtLeastAsync(buffer, MaxBytes, throwOnEndOfStream: false, limit.Token);
                return Encoding.UTF8.GetString(buffer, 0, length);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                throw new HttpRequestException("Siteye ulaşılamadı.", ex);
            }
        }

        private static IEnumerable<Uri> ContactPages(string html, Uri home)
        {
            var all = HrefRegex().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
            IEnumerable<string> With(params string[] words) => all.Where(x => words.Any(w => x.Contains(w, StringComparison.OrdinalIgnoreCase)));

            // Önce iletişim; adres çoğu zaman KVKK metninde ya da hakkımızda sayfasında da yazar
            return With("iletisim", "ileti%C5%9Fim", "iletişim", "contact", "bize-ulas", "bizeulas").Take(3).Concat(ContactPaths.Take(1))
                .Concat(With("kvkk", "aydinlatma", "hakkimizda", "kurumsal", "about", "gizlilik")).Concat(ContactPaths.Skip(1))
                .Select(x => Uri.TryCreate(home, x, out var u) ? u : null)
                .Where(u => u != null && u.Scheme is "http" or "https" && SameSite(u.Host, home.Host))
                .Select(u => u!)
                .Distinct();
        }

        private static string Bare(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
        internal static bool SameSite(string a, string b) => Bare(a).Equals(Bare(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>Sayfadaki en uygun adres: önce sitenin kendi alan adı, sonra "info" gibi genel kutular.</summary>
        public static string? Pick(string html, string host)
        {
            try
            {
                var text = WebUtility.HtmlDecode(html).Replace("%40", "@").Replace("%20", " ")
                    .Replace("\\n", " ").Replace("\\r", " ").Replace("\\t", " ")
                    .Replace("\\u0040", "@", StringComparison.OrdinalIgnoreCase);
                text = HiddenAtRegex().Replace(text, "@");
                text = HiddenDotRegex().Replace(text, ".");

                return EmailRegex().Matches(text).Select(m => m.Value)
                    .Concat(CloudflareRegex().Matches(html).Select(m => DecodeCloudflare(m.Groups[1].Value)).Where(x => EmailRegex().Match(x).Value == x))
                    .Select(x => x.ToLowerInvariant())
                    .Where(IsUsable)
                    .Distinct()
                    .OrderByDescending(x => SameSite(x.Split('@')[1], host))
                    .ThenByDescending(x => x.Split('@')[0] is "info" or "iletisim" or "bilgi" or "contact" or "destek" or "satis" or "support" or "merhaba" or "hello")
                    .ThenBy(x => x.Split('@')[0] is "security" or "abuse" or "privacy" or "kvkk" or "webmaster" or "kariyer" or "ik")
                    .FirstOrDefault();
            }
            catch (RegexMatchTimeoutException) { return null; }
        }

        private static bool IsUsable(string email)
        {
            if (email.Length > 150)
                return false;

            string name = email.Split('@')[0], domain = email.Split('@')[1], ending = domain[(domain.LastIndexOf('.') + 1)..];

            return ending is not ("png" or "jpg" or "jpeg" or "gif" or "svg" or "webp" or "css" or "js" or "avif" or "ico" or "woff") &&
                   !(domain.StartsWith("example.") || domain.StartsWith("domain.") || domain.StartsWith("ornek.") || domain is "email.com" or "site.com" or "mail.com") &&
                   !domain.EndsWith("sentry.io") && !domain.Contains("wixpress") && !domain.EndsWith("schema.org") &&
                   !name.StartsWith("noreply") && !name.StartsWith("no-reply");
        }

        private static string DecodeCloudflare(string hex)
        {
            if (hex.Length % 2 != 0) hex = hex[..^1];
            var data = Convert.FromHexString(hex);
            return Encoding.UTF8.GetString(data.Skip(1).Select(b => (byte)(b ^ data[0])).ToArray());
        }
    }
}
