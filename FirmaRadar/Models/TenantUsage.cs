using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    /// <summary>Müşterinin bir aydaki kullanımı. Kayıt silinse bile kota geri gelmez.</summary>
    public class TenantUsage
    {
        public int Id { get; set; }
        public int TenantId { get; set; }

        /// <summary>yyyyMM</summary>
        [Required, StringLength(6)]
        public string Period { get; set; } = string.Empty;

        public int SearchCount { get; set; }
        public int MailCount { get; set; }
        public int SmsCount { get; set; }

        public Tenant? Tenant { get; set; }
    }
}
