using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class AppUser
    {
        public int Id { get; set; }

        public int? TenantId { get; set; }

        [Required]
        [StringLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Role { get; set; } = "User";

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public Tenant? Tenant { get; set; }
    }
}