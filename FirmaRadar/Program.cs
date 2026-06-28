using FirmaRadar.Data;
using FirmaRadar.Filters;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using FirmaRadar.Services.Sms;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<RequireLoginFilter>();
});

builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();

builder.Services.AddScoped<GooglePlacesService>();
builder.Services.AddScoped<LimitService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<SmsProviderFactory>();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    db.Database.Migrate();

    // Subscription plans seed
    if (!db.SubscriptionPlans.Any())
    {
        db.SubscriptionPlans.AddRange(
            new SubscriptionPlan
            {
                PlanName = "Starter",
                LeadLimit = 500,
                MailLimit = 100,
                SmsLimit = 50,
                MonthlyPrice = 499
            },
            new SubscriptionPlan
            {
                PlanName = "Pro",
                LeadLimit = 5000,
                MailLimit = 2000,
                SmsLimit = 500,
                MonthlyPrice = 1499
            },
            new SubscriptionPlan
            {
                PlanName = "Enterprise",
                LeadLimit = 0,
                MailLimit = 0,
                SmsLimit = 0,
                MonthlyPrice = 4999,
                IsUnlimited = true
            }
        );
        db.SaveChanges();
    }

    // SuperAdmin seed
    if (!db.AppUsers.Any(x => x.Role == "SuperAdmin"))
    {
        db.AppUsers.Add(new AppUser
        {
            TenantId = null,
            FullName = "Super Admin",
            Email = "admin@firmaradar.com",
            PasswordHash = PasswordHelper.Hash("Admin123!"),
            Role = "SuperAdmin",
            IsActive = true,
            CreatedAt = DateTime.Now
        });
        db.SaveChanges();
    }

    // System mail templates seed
    if (!db.MailTemplates.Any(x => x.IsSystemTemplate))
    {
        db.MailTemplates.AddRange(
            new MailTemplate
            {
                TemplateName = "İlk Tanıtım Maili",
                Subject = "{FirmaAdi} için iş geliştirme önerisi",
                Body = "Merhaba {FirmaAdi},\n\nFirmanızın dijital görünürlüğünü ve müşteri kazanım sürecini güçlendirebilecek çözümlerimiz hakkında size kısa bir bilgi vermek isteriz.\n\nAmacımız, işletmenizin daha fazla potansiyel müşteriye ulaşmasına ve satış süreçlerini daha düzenli yönetmesine yardımcı olmak.\n\nUygun olduğunuz bir zamanda kısa bir görüşme planlayabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true,
                CreatedAt = DateTime.Now
            },
            new MailTemplate
            {
                TemplateName = "Randevu Talebi",
                Subject = "{FirmaAdi} için kısa görüşme talebi",
                Body = "Merhaba {FirmaAdi},\n\nFirmanız için uygun olabilecek çözümlerimizi kısaca anlatmak isteriz.\n\nGörüşmemiz yaklaşık 10-15 dakika sürecektir. Size uygun bir gün ve saat paylaşırsanız memnuniyetle planlama yapabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true,
                CreatedAt = DateTime.Now
            },
            new MailTemplate
            {
                TemplateName = "Teklif Sonrası Takip",
                Subject = "{FirmaAdi} teklif süreci hakkında",
                Body = "Merhaba {FirmaAdi},\n\nDaha önce paylaştığımız teklif ve çözüm önerisiyle ilgili düşüncelerinizi öğrenmek isteriz.\n\nAklınıza takılan bir konu varsa memnuniyetle açıklayabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true,
                CreatedAt = DateTime.Now
            },
            new MailTemplate
            {
                TemplateName = "Cevap Gelmeyen Lead Takibi",
                Subject = "{FirmaAdi} ile tekrar iletişime geçmek istedik",
                Body = "Merhaba {FirmaAdi},\n\nDaha önce sizinle iletişime geçmiştik. Yoğunluğunuzdan dolayı dönüş yapamamış olabilirsiniz.\n\nFirmanız için faydalı olabilecek çözüm önerilerimizi kısa bir görüşmede paylaşmak isteriz.\n\nUygun olduğunuzda bize dönüş yapabilirsiniz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true,
                CreatedAt = DateTime.Now
            },
            new MailTemplate
            {
                TemplateName = "Demo Daveti",
                Subject = "{FirmaAdi} için demo daveti",
                Body = "Merhaba {FirmaAdi},\n\nSize sunduğumuz çözümü daha net gösterebilmek için kısa bir demo gerçekleştirmek isteriz.\n\nDemo sırasında sistemin firmanıza nasıl katkı sağlayabileceğini örneklerle gösterebiliriz.\n\nUygun olduğunuz bir zamanı paylaşırsanız planlayalım.\n\nİyi çalışmalar.",
                IsSystemTemplate = true,
                CreatedAt = DateTime.Now
            }
        );
        db.SaveChanges();
    }
}
catch (Exception ex)
{
    Console.WriteLine("DATABASE INIT HATASI: " + ex.Message);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
