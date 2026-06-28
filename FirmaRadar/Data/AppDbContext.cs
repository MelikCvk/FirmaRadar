using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<Tenant> Tenants { get; set; }
        public DbSet<AppUser> AppUsers { get; set; }
        public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; }
        public DbSet<TenantSubscription> TenantSubscriptions { get; set; }
        public DbSet<TenantMailSetting> TenantMailSettings { get; set; }
        public DbSet<TenantSmsSetting> TenantSmsSettings { get; set; }

        public DbSet<Lead> Leads { get; set; }
        public DbSet<SmsTemplate> SmsTemplates { get; set; }
        public DbSet<SmsLog> SmsLogs { get; set; }

        public DbSet<MailTemplate> MailTemplates { get; set; }
        public DbSet<TenantMailTemplatePreference> TenantMailTemplatePreferences { get; set; }

        public DbSet<EmailLog> EmailLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // AppUser.Email → unique index (login hızlanır + race condition önlenir)
            modelBuilder.Entity<AppUser>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Lead: duplicate google place kontrolü + tenant filtresi
            modelBuilder.Entity<Lead>()
                .HasIndex(l => new { l.TenantId, l.GooglePlaceId });

            // Lead: status filtresi + dashboard sayımları
            modelBuilder.Entity<Lead>()
                .HasIndex(l => new { l.TenantId, l.Status });

            // EmailLog: lead bazlı log sıralaması
            modelBuilder.Entity<EmailLog>()
                .HasIndex(e => new { e.LeadId, e.SentAt });

            // SmsLog: lead bazlı log sıralaması
            modelBuilder.Entity<SmsLog>()
                .HasIndex(s => new { s.LeadId, s.SentAt });
        }
        public DbSet<SectorOption> SectorOptions { get; set; }
    }
}
