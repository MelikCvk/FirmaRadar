using System.Globalization;
using System.Text.RegularExpressions;
using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Paket indirim kodları (QR Menü ve Rendy ile aynı yapı). Bir müşteri aynı kodu bir kez kullanır;
    /// kullanım sayısı başarısız olmayan siparişlerdir (yarım kalan kart ödemesi sayılmaz).
    /// </summary>
    public partial class KuponServisi(AppDbContext db)
    {
        [GeneratedRegex("^[A-Z0-9-]{3,20}$")]
        private static partial Regex Bicim();

        public static string Temizle(string? kod) =>
            (kod ?? "").Trim().ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C').Replace(" ", "");

        private IQueryable<PaymentOrder> Kullanilanlar => db.PaymentOrders.Where(o => o.Coupon != null && o.Status != PaymentOrder.Failed
            && (o.Status != PaymentOrder.Pending || o.Method == PaymentOrder.Transfer));

        public int Kullanim(string kod, int? haric = null) => Kullanilanlar.Count(o => o.Coupon == kod && o.Id != haric);

        public async Task<List<(IndirimKuponu Kupon, int Kullanim)>> ListeAsync()
        {
            var kuponlar = await db.IndirimKuponlari.AsNoTracking().OrderByDescending(k => k.Aktif).ThenByDescending(k => k.Id).ToListAsync();
            var sayilar = await Kullanilanlar.GroupBy(o => o.Coupon!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            return kuponlar.Select(k => (k, sayilar.GetValueOrDefault(k.Kod))).ToList();
        }

        /// <summary>Kod hâlâ kullanılabilir mi (açık, süresi ve hakkı dolmamış)? Kullanılabilirse null.</summary>
        /// <param name="haricSiparis">Bu sipariş (aynı müşterinin bekleyen havalesi) kullanım sayılmaz.</param>
        public string? GecerlilikHatasi(IndirimKuponu? k, int? haricSiparis = null)
        {
            if (k == null || !k.Aktif) return "Bu indirim kodu geçerli değil.";
            if (k.SonTarih is { } son && DateTime.Now > son) return "Bu indirim kodunun süresi dolmuş.";
            if (k.Sinir is { } s && Kullanim(k.Kod, haricSiparis) >= s) return "Bu indirim kodunun kullanım hakkı dolmuş.";
            return null;
        }

        /// <summary>Kodu bulur ve doğrular; müşteri verilirse daha önce ödenmiş bir siparişte kullanıp kullanmadığına da bakar.</summary>
        public async Task<(IndirimKuponu? Kupon, string? Hata)> BulAsync(string? kod, int? tenantId = null, int? haricSiparis = null)
        {
            var temiz = Temizle(kod);
            if (temiz.Length == 0) return (null, "İndirim kodunu yazın.");
            var k = await db.IndirimKuponlari.AsNoTracking().FirstOrDefaultAsync(x => x.Kod == temiz);
            if (GecerlilikHatasi(k, haricSiparis) is { } h) return (null, h);
            if (tenantId is { } id && await db.PaymentOrders.AnyAsync(o => o.TenantId == id && o.Coupon == k!.Kod && o.Status == PaymentOrder.Paid))
                return (null, "Bu indirim kodunu daha önce kullandınız.");
            return (k, null);
        }

        public static string? UygunlukHatasi(IndirimKuponu k, SubscriptionPlan plan) =>
            k.Uyar(plan) ? null : $"Bu kod yalnız {k.PlanName} pakette geçerli.";

        /// <summary>Yeni kod. <paramref name="sonGun"/>: yyyy-MM-dd, o günün sonuna kadar.</summary>
        public async Task<string?> EkleAsync(string? kod, string? tur, string? deger, int? planId, string? sonGun, string? sinir)
        {
            var k = Temizle(kod);
            if (!Bicim().IsMatch(k)) return "Kod 3–20 karakter olmalı; harf, rakam ve tire kullanın (ör. YENI15).";
            tur = tur == IndirimKuponu.Tutar ? IndirimKuponu.Tutar : IndirimKuponu.Yuzde;
            if (!decimal.TryParse((deger ?? "").Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) return "İndirim değerini yazın.";
            if (tur == IndirimKuponu.Yuzde && (d < 1 || d > 90 || d != Math.Floor(d))) return "Yüzde 1 ile 90 arasında tam sayı olmalı.";
            if (tur == IndirimKuponu.Tutar && (d < 1 || d > 1_000_000)) return "İndirim tutarı en az 1 TL olmalı.";
            DateTime? son = null;
            if (!string.IsNullOrWhiteSpace(sonGun))
            {
                if (!DateOnly.TryParseExact(sonGun, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var g)) return "Son günü seçin.";
                son = g.ToDateTime(new TimeOnly(23, 59, 59));
                if (son < DateTime.Now) return "Son gün geçmişte olamaz.";
            }
            int? n = null;
            if (!string.IsNullOrWhiteSpace(sinir))
            {
                if (!int.TryParse(sinir, out var x) || x is < 1 or > 100_000) return "Kullanım sınırı 1 ya da daha büyük bir sayı olmalı.";
                n = x;
            }
            SubscriptionPlan? plan = null;
            if (planId is { } pid && (plan = await db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid)) == null) return "Paket bulunamadı.";
            if (await db.IndirimKuponlari.AnyAsync(x => x.Kod == k)) return "Bu kod zaten var.";
            db.IndirimKuponlari.Add(new IndirimKuponu { Kod = k, Tur = tur, Deger = d, SubscriptionPlanId = plan?.Id, PlanName = plan?.PlanName, SonTarih = son, Sinir = n });
            await db.SaveChangesAsync();
            return null;
        }

        public async Task<bool> AktifAsync(int id, bool aktif) =>
            await db.IndirimKuponlari.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Aktif, aktif)) > 0;
    }
}
