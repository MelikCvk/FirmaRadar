using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace FirmaRadar.Services
{
    /// <summary>Maillerin altındaki "listeden çık" bağlantısı. Kod tahmin edilemez ve yalnızca o firmaya aittir.</summary>
    public class UnsubscribeLinks
    {
        private readonly IDataProtector _protector;
        private readonly string _siteUrl;

        public UnsubscribeLinks(IDataProtectionProvider provider, IConfiguration configuration)
        {
            _protector = provider.CreateProtector("FirmaRadar.Unsubscribe.v1");
            _siteUrl = (configuration["Site:Adres"] ?? "").TrimEnd('/');
        }

        public string SiteUrl(HttpRequest request) => _siteUrl.Length > 0 ? _siteUrl : $"{request.Scheme}://{request.Host}";

        public string Create(string siteUrl, int leadId)
        {
            return $"{siteUrl}/Unsubscribe/Index?t={_protector.Protect(leadId.ToString())}";
        }

        public int? Read(string? token)
        {
            if (string.IsNullOrEmpty(token))
                return null;

            try { return int.Parse(_protector.Unprotect(token)); }
            catch (Exception ex) when (ex is CryptographicException or FormatException) { return null; }
        }
    }
}
