using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class TenantMailSetting
    {
        public int Id { get; set; }

        public int TenantId { get; set; }

        [StringLength(150)]
        public string SmtpHost { get; set; } = string.Empty;

        public int SmtpPort { get; set; } = 587;

        [StringLength(150)]
        public string MailAddress { get; set; } = string.Empty;

        public string MailPassword { get; set; } = string.Empty;

        [StringLength(150)]
        public string SenderName { get; set; } = string.Empty;

        public Tenant? Tenant { get; set; }
    }
}