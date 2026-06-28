namespace FirmaRadar.Models
{
    public class TenantMailTemplatePreference
    {
        public int Id { get; set; }

        public int TenantId { get; set; }

        public int MailTemplateId { get; set; }

        public bool IsHidden { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public Tenant? Tenant { get; set; }

        public MailTemplate? MailTemplate { get; set; }
    }
}