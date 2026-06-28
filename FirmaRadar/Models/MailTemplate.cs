using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class MailTemplate
    {
        public int Id { get; set; }

        public int? TenantId { get; set; }

        public bool IsSystemTemplate { get; set; } = false;

        [Required]
        [StringLength(200)]
        public string TemplateName { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Subject { get; set; } = string.Empty;

        [Required]
        public string Body { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public int UsageCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public Tenant? Tenant { get; set; }
    }
}