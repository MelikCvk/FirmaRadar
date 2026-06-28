using System.ComponentModel.DataAnnotations;

namespace FirmaRadar.Models
{
    public class TenantSmsSetting
    {
        public int Id { get; set; }

        public int TenantId { get; set; }

        [StringLength(100)]
        public string ProviderName { get; set; } = "Netgsm";

        [StringLength(150)]
        public string Username { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        [StringLength(250)]
        public string? ApiKey { get; set; }

        [StringLength(250)]
        public string? ApiSecret { get; set; }

        [StringLength(150)]
        public string? CustomerCode { get; set; }

        [StringLength(100)]
        public string Header { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public Tenant? Tenant { get; set; }
    }
}