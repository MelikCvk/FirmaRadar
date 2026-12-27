using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Google ile giriş ve kayıt. Yönetim → Site Ayarları'na Client ID ve gizli anahtar girilince giriş ekranında düğme çıkar.
    /// Akış: /giris/google → Google → /giris/google/donus; kod, sunucudan Google'a gizli anahtarla takas edilir.
    /// </summary>
    public class GoogleGirisi(SiteSettings settings, IHttpClientFactory http, IDataProtectionProvider provider, ILogger<GoogleGirisi> log)
    {
        public const string DonusYolu = "/giris/google/donus";

        public sealed record Kimlik(string Id, string Eposta, string Ad);
        /// <summary>Google'a giderken çereze konur; dönüşte aynı tarayıcı olduğunu kanıtlar.</summary>
        public sealed record Durum(string Kod, string Nonce, string? Donus);
        /// <summary>Google doğruladı, kayıt ya da ilk bağlama adımı bekleniyor.</summary>
        public sealed record Bekleyen(Kimlik Kisi, string? Donus);

        private readonly ITimeLimitedDataProtector _koruma = provider.CreateProtector("FirmaRadar.Google.v1").ToTimeLimitedDataProtector();

        private string IstemciId => settings["GoogleGirisId"].Trim();
        private string Gizli => settings["GoogleGirisGizli"].Trim();
        public bool Hazir => IstemciId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) && Gizli.Length > 0;

        public static string Rastgele() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        public string YetkiAdresi(string siteUrl, Durum durum) =>
            "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&scope=openid%20email%20profile&prompt=select_account"
            + $"&client_id={Uri.EscapeDataString(IstemciId)}&redirect_uri={Uri.EscapeDataString(siteUrl + DonusYolu)}&state={durum.Kod}&nonce={durum.Nonce}";

        public string Koru<T>(T deger) => _koruma.Protect(typeof(T).Name + JsonSerializer.Serialize(deger), TimeSpan.FromMinutes(15));

        public T? Coz<T>(string? metin) where T : class
        {
            if (string.IsNullOrEmpty(metin)) return null;
            try
            {
                var m = _koruma.Unprotect(metin);
                return m.StartsWith(typeof(T).Name + "{", StringComparison.Ordinal) ? JsonSerializer.Deserialize<T>(m[typeof(T).Name.Length..]) : null;
            }
            catch (Exception e) when (e is CryptographicException or JsonException) { return null; }
        }

        /// <summary>Google'dan dönen kodu takas eder; e-postası Google'ca doğrulanmış kişi ya da null.</summary>
        public async Task<Kimlik?> KimlikAlAsync(string kod, string siteUrl, string nonce, CancellationToken iptal)
        {
            try
            {
                using var yanit = await http.CreateClient().PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["code"] = kod,
                    ["client_id"] = IstemciId,
                    ["client_secret"] = Gizli,
                    ["redirect_uri"] = siteUrl + DonusYolu,
                    ["grant_type"] = "authorization_code"
                }), iptal);

                if (!yanit.IsSuccessStatusCode)
                {
                    log.LogWarning("Google kod takası başarısız: {Durum}", (int)yanit.StatusCode);
                    return null;
                }

                var json = JsonSerializer.Deserialize<JsonElement>(await yanit.Content.ReadAsStringAsync(iptal));
                return json.TryGetProperty("id_token", out var t) && t.GetString() is { } jwt ? Oku(jwt, IstemciId, nonce, DateTimeOffset.UtcNow) : null;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                log.LogWarning(e, "Google girişi tamamlanamadı");
                return null;
            }
        }

        /// <summary>
        /// id_token doğrudan Google'ın adresinden TLS ile alındığı için imza yerine içerik denetlenir (OpenID Connect 3.1.3.7):
        /// yayıncı, alıcı, süre, nonce ve e-postanın doğrulanmış olması.
        /// </summary>
        public static Kimlik? Oku(string jwt, string istemciId, string nonce, DateTimeOffset simdi)
        {
            var parca = jwt.Split('.');
            if (parca.Length != 3) return null;

            try
            {
                var p = parca[1].Replace('-', '+').Replace('_', '/');
                p += new string('=', (4 - p.Length % 4) % 4);
                var j = JsonSerializer.Deserialize<JsonElement>(Encoding.UTF8.GetString(Convert.FromBase64String(p)));

                string Al(string ad) => j.TryGetProperty(ad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";

                if (Al("iss") is not ("https://accounts.google.com" or "accounts.google.com")) return null;
                if (Al("aud") != istemciId || Al("nonce") != nonce) return null;
                if (DateTimeOffset.FromUnixTimeSeconds(j.GetProperty("exp").GetInt64()) < simdi) return null;

                var dogrulanmis = j.TryGetProperty("email_verified", out var d) && d.ValueKind == JsonValueKind.True || Al("email_verified") == "true";
                string id = Al("sub"), eposta = Al("email").ToLowerInvariant(), ad = Al("name");

                return dogrulanmis && id.Length is > 0 and <= 60 && eposta.Contains('@') && eposta.Length <= 150
                    ? new Kimlik(id, eposta, ad.Length > 150 ? ad[..150] : ad)
                    : null;
            }
            catch (Exception e) when (e is FormatException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentOutOfRangeException) { return null; }
        }
    }
}
