using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    /// <summary>Yönetim ekranından değiştirilen site ayarı. Gizli olanlar şifreli saklanır.</summary>
    public class SystemSetting
    {
        [Key, StringLength(60)]
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class PasswordResetToken
    {
        public int Id { get; set; }
        public int AppUserId { get; set; }
        /// <summary>Kodun kendisi değil özeti saklanır; veritabanını gören kişi kullanamaz.</summary>
        [StringLength(64)]
        public string TokenHash { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }
        public AppUser? AppUser { get; set; }
    }

    public class DemoRequest
    {
        public int Id { get; set; }
        [StringLength(150)] public string FullName { get; set; } = string.Empty;
        [StringLength(200)] public string CompanyName { get; set; } = string.Empty;
        [StringLength(150)] public string Email { get; set; } = string.Empty;
        [StringLength(50)] public string Phone { get; set; } = string.Empty;
        [StringLength(1000)] public string? Note { get; set; }
        public bool IsHandled { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class PaymentOrder
    {
        public const string Pending = "Bekliyor", Paid = "Ödendi", Failed = "Başarısız", Reported = "Onay bekliyor";
        public const string Card = "Kart", Transfer = "Havale";

        public int Id { get; set; }
        [StringLength(40)] public string OrderNo { get; set; } = string.Empty;
        public int TenantId { get; set; }
        public int SubscriptionPlanId { get; set; }
        [StringLength(100)] public string PlanName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        [StringLength(20)] public string Status { get; set; } = Pending;
        [StringLength(10)] public string Method { get; set; } = Card;
        [StringLength(300)] public string? Error { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? PaidAt { get; set; }
        /// <summary>Kullanılan indirim kodu; <see cref="Amount"/> indirimli tutardır.</summary>
        [StringLength(20)] public string? Coupon { get; set; }
        public decimal Discount { get; set; }
        public Tenant? Tenant { get; set; }
    }

    public class BulkJob
    {
        public const string Mail = "Mail", Sms = "SMS";
        public const string Running = "Sürüyor", Done = "Bitti", Stopped = "Durdu";

        public int Id { get; set; }
        public int? TenantId { get; set; }
        [StringLength(10)] public string Type { get; set; } = Mail;
        [StringLength(20)] public string Status { get; set; } = Running;
        public int? MailTemplateId { get; set; }
        [StringLength(300)] public string? Subject { get; set; }
        public string Message { get; set; } = string.Empty;
        /// <summary>Listeden çıkma bağlantısının kökü (site adresi).</summary>
        [StringLength(200)] public string SiteUrl { get; set; } = string.Empty;
        [StringLength(400)] public string? Error { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }
        public Tenant? Tenant { get; set; }
        public List<BulkJobItem> Items { get; set; } = [];
    }

    public class BulkJobItem
    {
        public const string Queued = "Sırada", Sending = "Gönderiliyor", Sent = "Gitti", Failed = "Gitmedi", Skipped = "Atlandı";

        public int Id { get; set; }
        public int BulkJobId { get; set; }
        public int LeadId { get; set; }
        [StringLength(20)] public string Status { get; set; } = Queued;
        [StringLength(300)] public string? Error { get; set; }
        public BulkJob? BulkJob { get; set; }
        public Lead? Lead { get; set; }
    }

    public class AuditLog
    {
        public int Id { get; set; }
        [StringLength(500)] public string Description { get; set; } = string.Empty;
        [StringLength(150)] public string? UserEmail { get; set; }
        public int? TenantId { get; set; }
        [StringLength(60)] public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class ErrorLog
    {
        public int Id { get; set; }
        [StringLength(300)] public string Path { get; set; } = string.Empty;
        [StringLength(500)] public string Message { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public int? TenantId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
