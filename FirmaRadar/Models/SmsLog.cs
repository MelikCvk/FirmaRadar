using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class SmsLog
    {
        public int Id { get; set; }

        public int? LeadId { get; set; }

        [Required]
        [StringLength(50)]
        public string ToPhone { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;

        public bool IsSuccess { get; set; } = false;

        public string? ErrorMessage { get; set; }

        public DateTime SentAt { get; set; } = DateTime.Now;

        public Lead? Lead { get; set; }
    }
}