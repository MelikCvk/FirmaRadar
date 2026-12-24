using FirmaRadar.Models;

namespace FirmaRadar.Helpers
{
    /// <summary>Firma Ara (açık veri) ve Firmalarım ekranlarının ortak iletişim ve internet sitesi filtreleri.</summary>
    public static class IletisimFiltre
    {
        public static readonly (string Deger, string Ad)[] Iletisim =
        [
            ("", "Hepsi"),
            ("eposta-veya-telefon", "E-postası veya telefonu olan"),
            ("eposta", "E-postası olan"),
            ("telefon", "Telefonu olan"),
            ("cep", "Cep telefonu olan (SMS, WhatsApp)"),
            ("eposta-ve-telefon", "Hem e-postası hem telefonu olan")
        ];

        public static readonly (string Deger, string Ad)[] Site = [("", "Hepsi"), ("var", "Sitesi olan"), ("yok", "Sitesi olmayan")];

        /// <summary>Açık veri dosyası için koşul. Orada boş alan NULL, telefon "05.." biçimindedir. Bilinmeyen değer filtrelemez.</summary>
        public static string Sql(string? iletisim, string? site) => iletisim switch
        {
            "eposta" => " AND Eposta IS NOT NULL",
            "telefon" => " AND Telefon IS NOT NULL",
            "cep" => " AND Telefon LIKE '05%'",
            "eposta-ve-telefon" => " AND Eposta IS NOT NULL AND Telefon IS NOT NULL",
            "eposta-veya-telefon" => " AND (Eposta IS NOT NULL OR Telefon IS NOT NULL)",
            _ => ""
        } + site switch { "var" => " AND Site IS NOT NULL", "yok" => " AND Site IS NULL", _ => "" };

        public static IQueryable<Lead> Uygula(IQueryable<Lead> q, string? iletisim, string? site)
        {
            q = iletisim switch
            {
                "eposta" => q.Where(x => x.Email != null && x.Email != ""),
                "telefon" => q.Where(x => x.Phone != null && x.Phone != ""),
                "cep" => q.Select(x => new { x, No = x.Phone!.Replace(" ", "").Replace("(", "").Replace(")", "").Replace("-", "").Replace("+", "") })
                    .Where(x => x.No.StartsWith("05") || x.No.StartsWith("5") || x.No.StartsWith("905") || x.No.StartsWith("00905")).Select(x => x.x),
                "eposta-ve-telefon" => q.Where(x => x.Email != null && x.Email != "" && x.Phone != null && x.Phone != ""),
                "eposta-veya-telefon" => q.Where(x => (x.Email != null && x.Email != "") || (x.Phone != null && x.Phone != "")),
                _ => q
            };
            return site switch
            {
                "var" => q.Where(x => x.Website != null && x.Website != ""),
                "yok" => q.Where(x => x.Website == null || x.Website == ""),
                _ => q
            };
        }
    }
}
