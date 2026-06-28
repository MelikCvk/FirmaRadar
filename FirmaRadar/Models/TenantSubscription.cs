namespace FirmaRadar.Models
{
    public class TenantSubscription
    {
        public int Id { get; set; }

        public int TenantId { get; set; }
        public int SubscriptionPlanId { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? EndsAt { get; set; }

        public bool IsActive { get; set; } = true;

        public Tenant? Tenant { get; set; }
        public SubscriptionPlan? SubscriptionPlan { get; set; }
    }
}