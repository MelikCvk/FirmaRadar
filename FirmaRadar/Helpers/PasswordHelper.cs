using System.Security.Cryptography;
using System.Text;

namespace FirmaRadar.Helpers
{
    public static class PasswordHelper
    {
        private const int Iterations = 100_000;
        private const int HashSize = 32;
        private const int SaltSize = 16;

        // Format: "pbkdf2:<salt_hex>:<hash_hex>"
        public static string Hash(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                HashSize);

            return $"pbkdf2:{Convert.ToHexString(salt)}:{Convert.ToHexString(hash)}";
        }

        private const string NoPasswordPrefix = "yok:";

        /// <summary>Google ile açılan hesap: hiçbir şifreyle eşleşmez. Rastgele kısım oturum damgası içindir.</summary>
        public static string NoPassword() => NoPasswordPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        public static bool HasPassword(string storedHash) => !storedHash.StartsWith(NoPasswordPrefix, StringComparison.Ordinal);

        /// <summary>Eski (tuzsuz) kayıt mı? Başarılı girişte yenilenir.</summary>
        public static bool NeedsRehash(string storedHash) => !storedHash.StartsWith("pbkdf2:", StringComparison.Ordinal);

        public static bool Verify(string password, string storedHash)
        {
            if (!HasPassword(storedHash)) return false;

            // Legacy SHA-256 (tuzsuz) — eski kayıtları da doğrula
            if (NeedsRehash(storedHash))
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(bytes) == storedHash;
            }

            var parts = storedHash.Split(':');
            if (parts.Length != 3) return false;

            var salt = Convert.FromHexString(parts[1]);
            var expectedHash = Convert.FromHexString(parts[2]);

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                HashSize);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
    }
}
