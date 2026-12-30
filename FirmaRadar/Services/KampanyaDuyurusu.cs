using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Kampanya duyurusu (Yönetim → Kampanya), QR Menü ve Rendy ile aynı yapı. Dört görünüm: açılır pencere, üst şerit, kayan yazı, köşe kartı.
    /// Yalnız aktif ve geçerli bir indirim koduyla gösterilir. Ayarlar SystemSettings'te "kampanya.*" anahtarlarıyla durur;
    /// her kayıtta sürüm artar, daha önce kapatanlara yeniden görünür.
    /// </summary>
    public class KampanyaDuyurusu(AppDbContext db, KuponServisi kuponlar)
    {
        public static readonly (string Kod, string Ad)[] Bicimler =
            [("pencere", "Açılır pencere (ortada)"), ("serit", "Üst şerit (sabit bant)"), ("kayan", "Kayan yazı (üstte akar)"), ("kose", "Köşe kartı (sol altta)")];
        public static readonly (string Kod, string Ad)[] Yerler =
            [("ikisi", "Tanıtım sitesi ve panel"), ("site", "Yalnız tanıtım sitesi"), ("panel", "Yalnız panel")];

        public sealed record Ayar(bool Acik, IReadOnlyList<string> Bicim, string Yer, string Baslik, string Metin, string Kod, string Dugme, string Adres, int Surum);

        /// <summary>Gösterilecek duyuru (geçerli kuponla).</summary>
        public sealed record Duyuru(IReadOnlyList<string> Bicimler, string Baslik, string Metin, string Kod, string Aciklama, string? SonGun, string Dugme, string Adres, int Surum);

        public static IReadOnlyList<string> BicimListesi(IEnumerable<string>? secim) =>
            Bicimler.Select(x => x.Kod).Where(k => secim?.Contains(k) == true).ToList();

        public async Task<Ayar> OkuAsync()
        {
            var d = await db.SystemSettings.AsNoTracking().Where(a => a.Key.StartsWith("kampanya.")).ToDictionaryAsync(a => a.Key[9..], a => a.Value);
            string O(string a, string v) => d.TryGetValue(a, out var x) ? x : v;
            return new Ayar(O("acik", "0") == "1", BicimListesi(O("bicim", "pencere").Split(',')), O("yer", "ikisi"),
                O("baslik", "Yeni müşterilere özel %15 indirim"), O("metin", "Kodu kopyalayın, paket alırken Paketim sayfasında kullanın."),
                O("kod", ""), O("dugme", "14 gün ücretsiz deneyin"), O("adres", "/kayit"), int.TryParse(O("surum", "1"), out var s) ? s : 1);
        }

        public async Task<string?> KaydetAsync(bool acik, string[]? bicim, string? yer, string? baslik, string? metin, string? kod, string? dugme, string? adres)
        {
            var secilen = BicimListesi(bicim);
            if (secilen.Count == 0) return "En az bir görünüm seçin.";
            if (secilen.Contains("serit") && secilen.Contains("kayan")) return "Üst şerit ve kayan yazı ikisi de sayfanın üstünde durur; yalnız birini seçin.";
            yer = Yerler.Any(x => x.Kod == yer) ? yer : "ikisi";
            baslik = (baslik ?? "").Trim(); metin = (metin ?? "").Trim(); dugme = (dugme ?? "").Trim(); adres = (adres ?? "").Trim();
            var k = KuponServisi.Temizle(kod);
            if (baslik.Length is < 3 or > 80) return "Başlık 3–80 karakter olmalı.";
            if (metin.Length > 200) return "Açıklama en fazla 200 karakter olabilir.";
            if (dugme.Length > 30) return "Düğme yazısı en fazla 30 karakter olabilir.";
            if (adres.Length > 200 || (adres.Length > 0 && !(adres.StartsWith('/') && !adres.StartsWith("//")) && !adres.StartsWith("https://")))
                return "Düğme bağlantısı / ya da https:// ile başlamalı.";
            if (acik && kuponlar.GecerlilikHatasi(await db.IndirimKuponlari.AsNoTracking().FirstOrDefaultAsync(x => x.Kod == k)) != null)
                return "Yayınlamak için aktif ve geçerli bir indirim kodu seçin.";

            var degerler = new Dictionary<string, string>
            {
                ["acik"] = acik ? "1" : "0", ["bicim"] = string.Join(',', secilen), ["yer"] = yer!, ["baslik"] = baslik, ["metin"] = metin,
                ["kod"] = k, ["dugme"] = dugme, ["adres"] = adres, ["surum"] = ((await OkuAsync()).Surum + 1).ToString(),
            };
            var mevcut = await db.SystemSettings.Where(a => a.Key.StartsWith("kampanya.")).ToDictionaryAsync(a => a.Key);
            foreach (var (a, v) in degerler)
            {
                if (mevcut.TryGetValue("kampanya." + a, out var kayit)) kayit.Value = v;
                else db.SystemSettings.Add(new SystemSetting { Key = "kampanya." + a, Value = v });
            }
            await db.SaveChangesAsync();
            return null;
        }

        /// <summary>Gösterilecek duyuru; kapalıysa, bu yerde gösterilmiyorsa ya da kod geçersizse null. <paramref name="yer"/>: "site" ya da "panel".</summary>
        public async Task<Duyuru?> GetirAsync(string yer)
        {
            var a = await OkuAsync();
            if (!a.Acik || (a.Yer != "ikisi" && a.Yer != yer) || a.Kod.Length == 0) return null;
            var k = await db.IndirimKuponlari.AsNoTracking().FirstOrDefaultAsync(x => x.Kod == a.Kod);
            if (kuponlar.GecerlilikHatasi(k) != null) return null;
            return new Duyuru(a.Bicim.Count > 0 ? a.Bicim : ["pencere"], a.Baslik, a.Metin, k!.Kod, k.Aciklama, k.SonTarih?.ToString("dd.MM.yyyy"), a.Dugme, a.Adres, a.Surum);
        }

        public async Task<(bool Yayinda, string Yazi)> DurumAsync()
        {
            var a = await OkuAsync();
            if (!a.Acik) return (false, "Yayında değil: “Duyuruyu yayınla” işaretli değil.");
            var k = await db.IndirimKuponlari.AsNoTracking().FirstOrDefaultAsync(x => x.Kod == a.Kod);
            if (kuponlar.GecerlilikHatasi(k) != null) return (false, $"Yayında değil: {(a.Kod == "" ? "kod seçilmemiş" : a.Kod + " kodu durdurulmuş, süresi ya da kullanım hakkı dolmuş")}.");
            var yer = Yerler.First(x => x.Kod == a.Yer).Ad.ToLowerInvariant();
            var bicim = string.Join(" → ", a.Bicim.Select(b => Bicimler.First(x => x.Kod == b).Ad.Split(" (")[0].ToLowerInvariant()));
            return (true, $"Yayında: {yer} · {bicim} · kod {k!.Kod}");
        }

        /// <summary>Panelde yalnız henüz ödemesi olmayan (yeni) müşteriye gösterilir.</summary>
        public Task<bool> OdemesiVarAsync(int tenantId) => db.PaymentOrders.AnyAsync(o => o.TenantId == tenantId && o.Status == PaymentOrder.Paid);
    }
}
