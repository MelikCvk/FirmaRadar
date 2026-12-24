using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FirmaRadar.Models
{
    public class SubscriptionPlan
    {
        /// <summary>Yeni kayıtların paketi: satılmaz, mail ve SMS kapalıdır, aramalar kısa liste getirir.</summary>
        public const string Trial = "Deneme";

        public bool IsTrial => PlanName == Trial;

        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string PlanName { get; set; } = string.Empty;

        public int LeadLimit { get; set; }
        public int MailLimit { get; set; }
        public int SmsLimit { get; set; }

        /// <summary>Aylık Google arama hakkı. Google her aramayı ücretlendirdiği için sınırsız pakette de geçerlidir.</summary>
        public int SearchLimit { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal MonthlyPrice { get; set; }

        public bool IsUnlimited { get; set; } = false;

        /// <summary>Kapalıysa tanıtım sayfasında ve Paketim ekranında görünmez; paketi kullananlar etkilenmez.</summary>
        public bool IsVisible { get; set; } = true;

        public bool IsPopular { get; set; }

        [StringLength(40)]
        public string? Badge { get; set; }

        public int SortOrder { get; set; }
    }
}