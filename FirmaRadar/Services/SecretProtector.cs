using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Şifreleri veritabanına yazmadan önce şifreler. Anahtarlar App_Data/anahtarlar klasöründedir;
    /// o klasör kaybolursa kayıtlı mail/SMS şifreleri yeniden girilmelidir.
    /// </summary>
    public class SecretProtector
    {
        private const string Prefix = "enc:";
        private readonly IDataProtector _protector;

        public SecretProtector(IDataProtectionProvider provider) => _protector = provider.CreateProtector("FirmaRadar.Secrets.v1");

        public string Protect(string value) => string.IsNullOrEmpty(value) ? value : Prefix + _protector.Protect(value);

        public string Unprotect(string value)
        {
            if (string.IsNullOrEmpty(value) || !value.StartsWith(Prefix, StringComparison.Ordinal))
                return value;

            try { return _protector.Unprotect(value[Prefix.Length..]); }
            catch (CryptographicException) { return string.Empty; }
        }
    }
}
