using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FirmaRadar.Models
{
    public class Lead
    {
        public int Id { get; set; }

        public int? TenantId { get; set; }

        [Required]
        [StringLength(250)]
        public string CompanyName { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Phone { get; set; }

        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(250)]
        public string? Website { get; set; }

        [StringLength(500)]
        public string? Address { get; set; }

        [StringLength(100)]
        public string? City { get; set; }

        [StringLength(100)]
        public string? District { get; set; }

        [StringLength(100)]
        public string? Sector { get; set; }

        [StringLength(250)]
        public string? GooglePlaceId { get; set; }

        [StringLength(500)]
        public string? GoogleMapsUrl { get; set; }

        [Column(TypeName = "decimal(3,2)")]
        public decimal? Rating { get; set; }

        public int? ReviewCount { get; set; }

        [StringLength(50)]
        public string Status { get; set; } = "Yeni";

        /// <summary>E-posta araması: null (aranmadı), Queued, Found, NotFound, Error.</summary>
        [StringLength(20)]
        public string? EmailStatus { get; set; }

        public DateTime? EmailCheckedAt { get; set; }

        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        /// <summary>Doluysa firma ileti almak istemiyor; mail ve SMS gönderilmez.</summary>
        public DateTime? UnsubscribedAt { get; set; }

        /// <summary>WhatsApp sırasında işlendiği an. Sonucu WhatsAppResult'tadır.</summary>
        public DateTime? WhatsAppAt { get; set; }

        /// <summary>WhatsApp sonucu: Sent (yazıldı), None (numarada WhatsApp yok), Skip (uygun değil, geçildi).</summary>
        [StringLength(10)]
        public string? WhatsAppResult { get; set; }

        /// <summary>Site incelemesi: null (bakılmadı), Ok, NoSite, Unclear (Helpers/FirmaAlani.cs). Yalnızca yöneticinin firmalarında dolar.</summary>
        [StringLength(10)]
        public string? SiteState { get; set; }

        /// <summary>Sitede bulunanlar, virgülle: qr, menu, randevu.</summary>
        [StringLength(50)]
        public string? SiteFeatures { get; set; }

        public DateTime? SiteCheckedAt { get; set; }

        /// <summary>Bu gün panelde görünür: ilk mesajdan sonra hatırlatma, elle verilmişse arama (Helpers/Takip.cs).</summary>
        public DateTime? FollowUpAt { get; set; }

        /// <summary>Doluysa tek tek mail sırasında "uygun değil" denip geçilmiştir.</summary>
        public DateTime? MailSkippedAt { get; set; }

        /// <summary>Doluysa çöp kutusundadır; 30 gün sonra kalıcı silinir.</summary>
        public DateTime? DeletedAt { get; set; }

        public Tenant? Tenant { get; set; }
    }
}