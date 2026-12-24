using FirmaRadar.Helpers;
using FirmaRadar.Models;
using Microsoft.Data.Sqlite;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Ücretsiz firma araması: App_Data/firma-verisi-*.db (Overture Maps açık verisi, yalnızca okunur). Dosyayı firma-verisi.yml her ay yeniler.
    /// En yeni adlı dosya kullanılır; bağlantı havuzu kapalıdır, eski dosya sunucuda kilitli kalmaz.
    /// </summary>
    public class AcikVeri(AppPaths paths, ILogger<AcikVeri> logger)
    {
        public const string IdOnEki = "ov:";
        /// <summary>Bir aramada ekrana gelen en çok firma; kaydedilenler gizlendiği için aynı arama sıradakileri getirir.</summary>
        public const int EnCok = 500;

        public record Dosya(string Yol, string Surum, string Il, int Sayi, List<string> Ilceler, List<(string Ad, string Yol)> Kategoriler);
        public record Sonuc(List<PlaceResult> Firmalar, int Toplam, int Gizli, List<string> Mahalleler);

        private Dosya? _dosya;

        /// <summary>Veri yoksa ya da okunamıyorsa null; arama ekranı o zaman yalnızca Google ile çalışır.</summary>
        public Dosya? Bilgi
        {
            get
            {
                var yol = Directory.Exists(paths.Root) ? Directory.GetFiles(paths.Root, "firma-verisi-*.db").Max(StringComparer.Ordinal) : null;
                if (yol == null) return _dosya = null;
                if (_dosya?.Yol == yol) return _dosya;
                try
                {
                    using var c = Ac(yol);
                    var bilgi = Oku(c, "SELECT Ad, Deger FROM Bilgi", r => (r.GetString(0), r.GetString(1))).ToDictionary(x => x.Item1, x => x.Item2);
                    return _dosya = new Dosya(yol, bilgi["Surum"], bilgi["Il"], int.Parse(bilgi["Sayi"]),
                        Oku(c, "SELECT DISTINCT Ilce FROM Firma", r => r.GetString(0)).Order(StringComparer.Create(new("tr-TR"), true)).ToList(),
                        Oku(c, "SELECT Ad, Yol FROM Kategori", r => (r.GetString(0), r.GetString(1))));
                }
                catch (Exception ex) when (ex is SqliteException or KeyNotFoundException)
                {
                    logger.LogError(ex, "Açık firma verisi okunamadı");
                    return null;
                }
            }
        }

        public static string Rakam(string? telefon)
        {
            var no = new string((telefon ?? "").Where(char.IsAsciiDigit).ToArray());
            return no.Length < 10 ? no : no[^10..];
        }

        /// <param name="kayitli">Listede olan firmanın gizlenmesi için: kimlik ve telefona bakar.</param>
        public Sonuc Ara(Dosya dosya, List<string> ilceler, List<string> mahalleler, List<string> sektorler, string? iletisim, string? site, int enCok, Func<string, string?, bool> kayitli)
        {
            using var c = Ac(dosya.Yol);
            var gorulen = new HashSet<string>();
            var mahalleSay = new Dictionary<string, int>();
            var gruplar = new List<List<PlaceResult>>();
            int toplam = 0, gizli = 0;

            foreach (var sektor in sektorler)
            {
                var (kategoriler, kaliplar) = AcikVeriSektor.Bul(sektor);
                using var k = c.CreateCommand();
                string P(object deger) { var ad = "$p" + k.Parameters.Count; k.Parameters.AddWithValue(ad, deger); return ad; }
                string Liste(IEnumerable<string> x) => string.Join(",", x.Select(P));

                var uyan = dosya.Kategoriler.Where(x => kategoriler.Any(y => x.Yol.Contains("," + y + ","))).Select(x => x.Ad).ToList();
                var kategori = uyan.Count > 0 ? $"Kategori IN ({Liste(uyan)})" : "1=0";
                var sart = string.Join(" OR ", kaliplar.Select(x => "AdSade LIKE " + P(x)).Prepend(kategori));
                if (ilceler.Count > 0) sart = $"({sart}) AND IlceSade IN ({Liste(ilceler.Select(AcikVeriSektor.Sade))})";
                else sart = $"({sart})";
                if (mahalleler.Count > 0) sart += $" AND MahalleSade IN ({Liste(mahalleler.Select(MahalleSade))})";
                sart += IletisimFiltre.Sql(iletisim, site);
                k.CommandText = $"SELECT Id, Ad, Telefon, Site, Adres, Ilce, Mahalle, Eposta FROM Firma WHERE {sart} ORDER BY {kategori} DESC, Guven DESC, Id";

                var grup = new List<PlaceResult>();
                using var r = k.ExecuteReader();
                string? S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
                while (r.Read())
                {
                    var id = IdOnEki + r.GetString(0);
                    if (!gorulen.Add(id)) continue;
                    if (S(6) is { } m) mahalleSay[m] = mahalleSay.GetValueOrDefault(m) + 1;
                    if (kayitli(id, S(2))) { gizli++; continue; }
                    toplam++;
                    if (grup.Count >= enCok) continue;
                    var yer = string.Join(", ", new[] { S(4), S(6) is { } mh && !AcikVeriSektor.Sade(S(4)).Contains(AcikVeriSektor.Sade(mh)) ? mh + " Mah." : null, S(5) + "/" + dosya.Il }.Where(x => x != null));
                    grup.Add(new PlaceResult
                    {
                        PlaceId = id, CompanyName = S(1), Phone = S(2), Website = S(3), Address = yer, Email = S(7), SearchSector = sektor, SearchDistrict = S(5),
                        GoogleMapsUrl = Text.Cut("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(Text.Cut(S(1), 60) + " " + S(5) + " " + dosya.Il), 500)
                    });
                }
                gruplar.Add(grup);
            }

            // Çok sektör seçilince ilki bütün yeri kaplamasın: her sektörden sırayla alınır, ekranda sektör sırası korunur
            var pay = new int[gruplar.Count];
            for (int kalan = enCok, tur = 0; kalan > 0 && gruplar.Any(g => g.Count > tur); tur++)
                for (var i = 0; i < pay.Length && kalan > 0; i++)
                    if (gruplar[i].Count > tur) { pay[i]++; kalan--; }

            return new Sonuc(gruplar.SelectMany((g, i) => g.Take(pay[i])).ToList(), toplam, gizli,
                mahalleSay.OrderByDescending(x => x.Value).Take(30).Select(x => x.Key).ToList());
        }

        private static string MahalleSade(string s) => System.Text.RegularExpressions.Regex.Replace(AcikVeriSektor.Sade(s), " (mah|mh|mahallesi|mahalle)$", "");

        private static SqliteConnection Ac(string yol)
        {
            var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = yol, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            c.Open();
            return c;
        }

        private static List<T> Oku<T>(SqliteConnection c, string sql, Func<SqliteDataReader, T> f)
        {
            using var k = c.CreateCommand();
            k.CommandText = sql;
            using var r = k.ExecuteReader();
            var l = new List<T>();
            while (r.Read()) l.Add(f(r));
            return l;
        }
    }
}
