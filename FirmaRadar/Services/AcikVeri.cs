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

        /// <summary>Kaç sektör seçilirse seçilsin veri bir kez taranır. Firma önce kategorisine, tutmazsa adındaki kelimeye göre bir sektöre girer.</summary>
        /// <param name="kalanlar">Hiçbir sektöre uymayan firmalar da "Diğer" olarak gelsin mi (bütün sektörler seçilince).</param>
        /// <param name="kayitli">Listede olan firmanın gizlenmesi için: kimlik ve telefona bakar.</param>
        public Sonuc Ara(Dosya dosya, List<string> ilceler, List<string> mahalleler, List<string> sektorler, bool kalanlar, string? iletisim, string? site, int enCok, Func<string, string?, bool> kayitli)
        {
            var kategoriSektor = new Dictionary<string, int>();
            var kelimeSektor = new Dictionary<string, List<(string Kelime, int Sektor)>>(); // ilk iki harfe göre
            for (var i = 0; i < sektorler.Count; i++)
            {
                var (kategoriler, kelimeler) = AcikVeriSektor.Bul(sektorler[i]);
                foreach (var (ad, _) in dosya.Kategoriler.Where(x => kategoriler.Any(y => x.Yol.Contains("," + y + ",")))) kategoriSektor.TryAdd(ad, i);
                foreach (var x in kelimeler)
                {
                    if (!kelimeSektor.TryGetValue(x[..3], out var l)) kelimeSektor[x[..3]] = l = [];
                    l.Add((x, i));
                }
            }
            var kelimeAra = kelimeSektor.GetAlternateLookup<ReadOnlySpan<char>>();

            int KelimeSektoru(string ad)
            {
                var en = int.MaxValue;
                for (var i = ad.IndexOf(' '); i >= 0 && i + 3 <= ad.Length; i = ad.IndexOf(' ', i + 1))
                    if (kelimeAra.TryGetValue(ad.AsSpan(i, 3), out var l))
                        foreach (var (kelime, sektor) in l)
                            if (sektor < en && ad.AsSpan(i).StartsWith(kelime, StringComparison.Ordinal)) en = sektor;
                return en == int.MaxValue ? -1 : en;
            }

            using var c = Ac(dosya.Yol);
            using var k = c.CreateCommand();
            string Liste(IEnumerable<string> x) => string.Join(",", x.Select(d => { var ad = "$p" + k.Parameters.Count; k.Parameters.AddWithValue(ad, d); return ad; }));
            var sart = "1=1";
            if (ilceler.Count > 0) sart += $" AND IlceSade IN ({Liste(ilceler.Select(AcikVeriSektor.Sade))})";
            if (mahalleler.Count > 0) sart += $" AND MahalleSade IN ({Liste(mahalleler.Select(MahalleSade))})";
            k.CommandText = $"SELECT Id, Kategori, AdSade, Guven, Ad, Telefon, Site, Adres, Ilce, Mahalle, Eposta FROM Firma WHERE {sart}{IletisimFiltre.Sql(iletisim, site)}";

            var mahalleSay = new Dictionary<string, int>();
            // Her sektörün en iyileri tutulur; en kötüsü başta durur ve yer dolunca o çıkar
            var enIyiler = new PriorityQueue<string?[], (bool Kategori, double Guven, string Id)>[sektorler.Count + 1];
            for (var i = 0; i < enIyiler.Length; i++) enIyiler[i] = new(Sira);
            var pay1 = Math.Min(enCok, Math.Max(20, 5 * enCok / Math.Max(1, sektorler.Count)));
            int toplam = 0, gizli = 0;

            using (var r = k.ExecuteReader())
            {
                string? S(int i) => r.IsDBNull(i) ? null : r.GetString(i);
                while (r.Read())
                {
                    var kategoriden = kategoriSektor.TryGetValue(r.GetString(1), out var sektor);
                    if (!kategoriden && (sektor = KelimeSektoru(r.GetString(2))) < 0)
                    {
                        if (!kalanlar) continue;
                        sektor = sektorler.Count;
                    }
                    var (id, tel, mahalle) = (IdOnEki + r.GetString(0), S(5), S(9));
                    if (mahalle != null) mahalleSay[mahalle] = mahalleSay.GetValueOrDefault(mahalle) + 1;
                    if (kayitli(id, tel)) { gizli++; continue; }
                    toplam++;
                    var (q, sira) = (enIyiler[sektor], (kategoriden, r.GetDouble(3), id));
                    if (q.Count >= pay1)
                    {
                        q.TryPeek(out _, out var enKotu);
                        if (Sira.Compare(sira, enKotu) <= 0) continue;
                        q.Dequeue();
                    }
                    q.Enqueue([id, S(4), tel, S(6), S(7), S(8), mahalle, S(10)], sira);
                }
            }

            var gruplar = enIyiler.Select((q, i) =>
            {
                var l = new List<PlaceResult>();
                while (q.TryDequeue(out var x, out _))
                {
                    var yer = string.Join(", ", new[] { x[4], x[6] is { } m && !AcikVeriSektor.Sade(x[4]).Contains(AcikVeriSektor.Sade(m)) ? m + " Mah." : null, x[5] + "/" + dosya.Il }.Where(y => y != null));
                    l.Add(new PlaceResult
                    {
                        PlaceId = x[0], CompanyName = x[1], Phone = x[2], Website = x[3], Address = yer, Email = x[7], SearchSector = i < sektorler.Count ? sektorler[i] : "Diğer", SearchDistrict = x[5],
                        GoogleMapsUrl = Text.Cut("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(Text.Cut(x[1], 60) + " " + x[5] + " " + dosya.Il), 500)
                    });
                }
                l.Reverse();
                return l;
            }).ToList();

            // Çok sektör seçilince ilki bütün yeri kaplamasın: her sektörden sırayla alınır, ekranda sektör sırası korunur
            var pay = new int[gruplar.Count];
            for (int kalan = enCok, tur = 0; kalan > 0 && gruplar.Any(g => g.Count > tur); tur++)
                for (var i = 0; i < pay.Length && kalan > 0; i++)
                    if (gruplar[i].Count > tur) { pay[i]++; kalan--; }

            return new Sonuc(gruplar.SelectMany((g, i) => g.Take(pay[i])).ToList(), toplam, gizli,
                mahalleSay.OrderByDescending(x => x.Value).Take(30).Select(x => x.Key).ToList());
        }

        /// <summary>Bir sektörün toplam sayıları; tanıtım sayfaları için. Firma bilgisi içermez.</summary>
        public record Ozet(SektorSayfalari.Sayfa Sayfa, string Kod, int Toplam, int Telefon, int Site, int Eposta, List<(string Ad, int Sayi)> Ilceler, List<(string Ad, int Sayi)> Mahalleler);

        /// <summary>Bundan az firması olan sektöre sayfa açılmaz; içi boş sayfa Google'da zarar verir.</summary>
        public const int EnAzFirma = 20;

        private readonly Lock _ozetKilidi = new();
        private (string Yol, List<Ozet> Liste)? _ozetler;

        /// <summary>Sektör sayfalarının sayıları. Dosya bir kez taranır, yenisi gelene kadar bellekte kalır. Eşleşme Ara ile aynıdır.</summary>
        public List<Ozet> Ozetler()
        {
            if (Bilgi is not { } dosya) return [];
            lock (_ozetKilidi)
            {
                if (_ozetler is { } hazir && hazir.Yol == dosya.Yol) return hazir.Liste;
                try
                {
                    var liste = OzetCikar(dosya);
                    _ozetler = (dosya.Yol, liste);
                    return liste;
                }
                catch (SqliteException ex)
                {
                    logger.LogError(ex, "Sektör özetleri çıkarılamadı");
                    return [];
                }
            }
        }

        private static List<Ozet> OzetCikar(Dosya dosya)
        {
            var kurallar = SektorSayfalari.Liste.Select(s =>
            {
                var (kategoriler, kelimeler) = AcikVeriSektor.Bul(s.Sektor);
                return (Kategoriler: dosya.Kategoriler.Where(x => kategoriler.Any(y => x.Yol.Contains("," + y + ","))).Select(x => x.Ad).ToHashSet(), Kelimeler: kelimeler);
            }).ToArray();
            var say = kurallar.Select(_ => (Adet: new int[4], Ilce: new Dictionary<string, int>(), Mahalle: new Dictionary<string, int>())).ToArray();

            using var c = Ac(dosya.Yol);
            using var k = c.CreateCommand();
            k.CommandText = "SELECT Kategori, AdSade, Ilce, Mahalle, Telefon IS NOT NULL, Site IS NOT NULL, Eposta IS NOT NULL FROM Firma";
            using var r = k.ExecuteReader();
            while (r.Read())
            {
                var (kategori, ad) = (r.GetString(0), r.GetString(1));
                for (var i = 0; i < kurallar.Length; i++)
                {
                    if (!kurallar[i].Kategoriler.Contains(kategori) && !kurallar[i].Kelimeler.Any(x => ad.Contains(x, StringComparison.Ordinal))) continue;
                    var (adet, ilce, mahalle) = say[i];
                    adet[0]++;
                    for (var j = 1; j < 4; j++) if (r.GetBoolean(j + 3)) adet[j]++;
                    ilce[r.GetString(2)] = ilce.GetValueOrDefault(r.GetString(2)) + 1;
                    if (!r.IsDBNull(3)) { var m = $"{r.GetString(3)}, {r.GetString(2)}"; mahalle[m] = mahalle.GetValueOrDefault(m) + 1; }
                }
            }

            static List<(string, int)> Sirala(Dictionary<string, int> x, int en) =>
                x.OrderByDescending(y => y.Value).ThenBy(y => y.Key, StringComparer.Create(new("tr-TR"), true)).Take(en).Select(y => (y.Key, y.Value)).ToList();

            return SektorSayfalari.Liste.Select((s, i) => new Ozet(s, SektorSayfalari.Kod(dosya.Il, s), say[i].Adet[0], say[i].Adet[1], say[i].Adet[2], say[i].Adet[3], Sirala(say[i].Ilce, 100), Sirala(say[i].Mahalle, 8)))
                .Where(x => x.Toplam >= EnAzFirma).ToList();
        }

        private static readonly Comparer<(bool Kategori, double Guven, string Id)> Sira = Comparer<(bool Kategori, double Guven, string Id)>.Create((a, b) =>
            a.Kategori != b.Kategori ? a.Kategori.CompareTo(b.Kategori) : a.Guven != b.Guven ? a.Guven.CompareTo(b.Guven) : string.CompareOrdinal(b.Id, a.Id));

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
