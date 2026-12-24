using FirmaRadar.Models;
using FirmaRadar.Services;
using FirmaRadar.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Data
{
    public class AppDbContext : DbContext
    {
        private readonly SecretProtector _secrets;

        public AppDbContext(DbContextOptions<AppDbContext> options, SecretProtector secrets)
            : base(options)
        {
            _secrets = secrets;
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
        public DbSet<SectorOption> SectorOptions { get; set; }
        public DbSet<TenantUsage> TenantUsages { get; set; }

        // SQLite ondalık sayıyı metin saklar ve sıralayamaz; sayı olarak yazılır
        protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
            builder.Properties<decimal>().HaveConversion<double>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.HasDbFunction(typeof(Text).GetMethod(nameof(Text.Fold))!).HasName("katla");

            modelBuilder.Entity<Lead>().HasIndex(l => l.EmailStatus);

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

            modelBuilder.Entity<TenantUsage>()
                .HasIndex(x => new { x.TenantId, x.Period })
                .IsUnique();

            // Müşterilerin mail/SMS şifreleri veritabanında şifreli durur
            modelBuilder.Entity<TenantMailSetting>().Property(x => x.MailPassword)
                .HasConversion(v => _secrets.Protect(v), v => _secrets.Unprotect(v));
            modelBuilder.Entity<TenantSmsSetting>().Property(x => x.Password)
                .HasConversion(v => _secrets.Protect(v), v => _secrets.Unprotect(v));
            modelBuilder.Entity<TenantSmsSetting>().Property(x => x.ApiKey)
                .HasConversion(v => _secrets.Protect(v!), v => _secrets.Unprotect(v));
            modelBuilder.Entity<TenantSmsSetting>().Property(x => x.ApiSecret)
                .HasConversion(v => _secrets.Protect(v!), v => _secrets.Unprotect(v));
        }
    }
}
