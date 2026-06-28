using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class Tenant
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string CompanyName { get; set; } = string.Empty;

        [StringLength(100)]
        public string PackageName { get; set; } = "Starter";

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}