using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    /// <summary>
    /// Paket alımında indirim kodu (Yönetim → Kampanya). QR Menü ve Rendy ile aynı yapı.
    /// Müşteri Paketim'de kodu girer, indirimli fiyatı görür ve öyle öder. Başarısız ödemeler kullanım sayılmaz.
    /// </summary>
    public class IndirimKuponu
    {
        public const string Yuzde = "yuzde", Tutar = "tutar";

        public int Id { get; set; }
        [StringLength(20)] public string Kod { get; set; } = string.Empty;
        [StringLength(10)] public string Tur { get; set; } = Yuzde;
        /// <summary>Yüzde (1–90) ya da TL.</summary>
        public decimal Deger { get; set; }
        /// <summary>Yalnız bu pakette geçerli (null = hepsi).</summary>
        public int? SubscriptionPlanId { get; set; }
        [StringLength(100)] public string? PlanName { get; set; }
        /// <summary>Bu ana kadar geçerli (yerel saat, null = süresiz).</summary>
        public DateTime? SonTarih { get; set; }
        /// <summary>En fazla kaç kez kullanılır (null = sınırsız).</summary>
        public int? Sinir { get; set; }
        public bool Aktif { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public bool Uyar(SubscriptionPlan plan) => SubscriptionPlanId == null || SubscriptionPlanId == plan.Id;

        /// <summary>İndirim tutarı: fiyatın en fazla %90'ı, ödenecek tutar en az 1 TL.</summary>
        public decimal IndirimTutari(decimal fiyat)
        {
            var i = Tur == Tutar ? Deger : Math.Round(fiyat * Deger / 100m, 2);
            return Math.Max(0, Math.Min(i, Math.Min(Math.Round(fiyat * 0.9m, 2), fiyat - 1)));
        }

        public string Aciklama =>
            (Tur == Tutar ? $"{Deger:#,0.##} TL indirim" : $"%{Deger:0.##} indirim") + (PlanName is { } p ? $" · yalnız {p}" : "");
    }
}
