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

        /// <summary>Açıksa logolu, renkli ve düğmeli gönderilir (bkz. MailDesign); kapalıysa düz yazı.</summary>
        public bool IsDesigned { get; set; }

        [StringLength(80)] public string? BrandName { get; set; }
        [StringLength(150)] public string? Heading { get; set; }
        [StringLength(7)] public string? Color { get; set; }
        [StringLength(300)] public string? LogoUrl { get; set; }
        [StringLength(300)] public string? ImageUrl { get; set; }
        [StringLength(60)] public string? ButtonText { get; set; }
        [StringLength(300)] public string? ButtonUrl { get; set; }

        public bool IsActive { get; set; } = true;

        public int UsageCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public Tenant? Tenant { get; set; }
    }
}