using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class SmsTemplate
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string TemplateName { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}