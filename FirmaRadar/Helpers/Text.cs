using System.Net;
using System.Text.RegularExpressions;

namespace FirmaRadar.Helpers
{
    public static class Text
    {
        /// <summary>Türkiye numarasından wa.me bağlantısı; numara eksikse null.</summary>
        public static string? WhatsApp(string? phone)
        {
            var no = new string((phone ?? "").Where(char.IsAsciiDigit).ToArray()).TrimStart('0');
            if (no.Length == 10) no = "90" + no;
            return no.Length < 11 ? null : "https://wa.me/" + no;
        }

        /// <summary>Arama için: büyük/küçük harf ve Türkçe harf farkını yok sayar ("İSTANBUL" = "istanbul"). SQL içinde de kullanılır.</summary>
        public static string? Fold(string? value)
        {
            if (value == null)
                return null;

            var s = new System.Text.StringBuilder(value.Length);
            foreach (var c in value)
                s.Append(c switch
                {
                    'I' or 'İ' or 'ı' => 'i',
                    'ş' or 'Ş' => 's',
                    'ğ' or 'Ğ' => 'g',
                    'ç' or 'Ç' => 'c',
                    'ö' or 'Ö' => 'o',
                    'ü' or 'Ü' => 'u',
                    _ => char.ToLowerInvariant(c)
                });
            return s.ToString();
        }

        /// <summary>Bir CSV hücresi. "=", "+", "-", "@" ile başlayan metin Excel'de formül olarak çalışmasın diye tırnaklanır.</summary>
        public static string Csv(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
                value = "'" + value;

            return value.IndexOfAny([';', '"', '\n', '\r']) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static string? Cut(string? value, int max) =>
            value == null || value.Length <= max ? value : value[..max];

        /// <summary>Google'dan gelen uzun takip parametreli adresleri bozmadan kısaltır.</summary>
        public static string? CutUrl(string? url, int max)
        {
            if (url == null || url.Length <= max)
                return url;

            var bare = url.Split('?', '#')[0];
            return bare.Length <= max ? bare : null;
        }

        /// <summary>Yalnızca http/https adresleri bağlantı olur ("javascript:" gibi adresler çalışmaz).</summary>
        public static string SafeUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return "#";

            url = url.Trim();

            if (!url.Contains("://", StringComparison.Ordinal) && !url.Contains(':'))
                url = "https://" + url;

            return Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") ? u.AbsoluteUri : "#";
        }

        /// <summary>Düz metin yazılmış maili, satır başları korunacak şekilde HTML'e çevirir. HTML yazılmışsa dokunmaz.</summary>
        public static string ToHtml(string body) =>
            Regex.IsMatch(body, @"</?(p|br|div|table|a|b|strong|ul|ol|li|h[1-6]|span|img|html|body)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                ? body
                : WebUtility.HtmlEncode(body).Replace("\r\n", "\n").Replace("\n", "<br>\n");
    }

    public static class Phone
    {
        /// <summary>Türkiye cep numarasını 5XXXXXXXXX biçimine getirir. Sabit hat, 0850 veya geçersizse null (SMS alamaz).</summary>
        public static string? ToMobile(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return null;

            var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());

            if (digits.StartsWith("0090", StringComparison.Ordinal)) digits = digits[4..];
            else if (digits.Length == 12 && digits.StartsWith("90", StringComparison.Ordinal)) digits = digits[2..];
            else if (digits.Length == 11 && digits[0] == '0') digits = digits[1..];

            return digits.Length == 10 && digits[0] == '5' ? digits : null;
        }
    }
}
