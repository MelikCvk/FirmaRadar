namespace FirmaRadar.Models
{
    public class EmailLog
    {
        public int Id { get; set; }

        public int LeadId { get; set; }

        public string Email { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        public bool IsSuccess { get; set; }

        /// <summary>Gönderilemediyse nedeni.</summary>
        [System.ComponentModel.DataAnnotations.StringLength(500)]
        public string? ErrorMessage { get; set; }

        public DateTime SentAt { get; set; } = DateTime.Now;

        public Lead? Lead { get; set; }
    }
}