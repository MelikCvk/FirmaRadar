using System.Globalization;
using FirmaRadar.Data;
using FirmaRadar.Filters;
using FirmaRadar.Helpers;
using FirmaRadar.Services;
using FirmaRadar.Services.Sms;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var tr = CultureInfo.GetCultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentCulture = tr;
CultureInfo.DefaultThreadCurrentUICulture = tr;

var builder = WebApplication.CreateBuilder(args);

var paths = new AppPaths(builder.Configuration["VeriKlasoru"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data"));

try
{
    paths.EnsureWritable();
}
catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
{
    // Sunucuda App_Data'ya yazma izni yoksa çökmek yerine nedenini söyle
    var fallback = builder.Build();
    fallback.Logger.LogCritical(ex, "App_Data klasörüne yazılamıyor");
    fallback.Run(c => NotReadyPage.WriteAsync(c, "Sunucuda App_Data klasörüne yazma izni verilmesi gerekiyor (Plesk → Dosya Yöneticisi → App_Data → İzinler)."));
    fallback.Run();
    return;
}

// Sunucudaki gizli ayarlar (Google anahtarı)
builder.Configuration.AddJsonFile(paths.SettingsFile, optional: true, reloadOnChange: false);

builder.Services.AddSingleton(paths);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(paths.KeysDirectory))
    .SetApplicationName("firmaradar");

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<RequireLoginFilter>();
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.MaxModelBindingCollectionSize = 2000;
});

// Arama sonucu formunda firma başına 10 alan gider; varsayılan 1024 sınırı 100 firmada doluyordu
builder.Services.Configure<FormOptions>(o => o.ValueCountLimit = 20_000);
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();
builder.Services.ConfigureHttpClientDefaults(b => b.ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(20)));

builder.Services.AddSingleton<SecretProtector>();
builder.Services.AddSingleton<AttemptLimiter>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<UnsubscribeLinks>();
builder.Services.AddSingleton<SiteSettings>();
builder.Services.AddSingleton<Marka>();
builder.Services.AddSingleton<SystemMailer>();
builder.Services.AddSingleton<BulkWorker>();
builder.Services.AddHostedService(s => s.GetRequiredService<BulkWorker>());
builder.Services.AddScoped<MessageSender>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<PaytrService>();
builder.Services.AddScoped<KuponServisi>();
builder.Services.AddScoped<KampanyaDuyurusu>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<GoogleGirisi>();
builder.Services.AddSingleton<GoogleQuota>();
builder.Services.AddScoped<GooglePlacesService>();
builder.Services.AddScoped<LimitService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<BounceReader>();
builder.Services.AddScoped<SmsProviderFactory>();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(1);
    options.Cookie.Name = "fr_gecici";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = paths.DatabaseFile, ForeignKeys = true }.ToString())
    .AddInterceptors(SqliteFunctions.Instance));

builder.Services.AddSingleton<AcikVeri>();
builder.Services.AddSingleton<EmailFinder>();
builder.Services.AddHttpClient(EmailFinder.ClientName).ConfigurePrimaryHttpMessageHandler(PublicOnlyHandler.Create);
builder.Services.AddSingleton<EmailDiscoveryWorker>();
builder.Services.AddHostedService(s => s.GetRequiredService<EmailDiscoveryWorker>());
builder.Services.AddSingleton<SiteAnalizi>();
builder.Services.AddHostedService(s => s.GetRequiredService<SiteAnalizi>());
builder.Services.AddHostedService<BackupService>();

var app = builder.Build();

await app.Services.GetRequiredService<DatabaseInitializer>().EnsureReadyAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");

app.Use(async (c, next) =>
{
    var h = c.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    // PayTR, ödeme sonucunu kendi çerçevesinin içinde açabilir; yalnızca kendi sayfamızın içinde izin verilir
    h.XFrameOptions = c.Request.Path.StartsWithSegments("/odeme/sonuc") ? "SAMEORIGIN" : "DENY";
    h["Referrer-Policy"] = "same-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    // Ödeme sayfası PayTR çerçevesini ve boyutlandırma betiğini kullanır; başka dış kaynak yok
    h.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'unsafe-inline' https://www.paytr.com; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https:; frame-src 'self' https://www.paytr.com; object-src 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

// Panelden logo yüklendiyse tarayıcının kendiliğinden istediği simge de odur
app.Use(async (c, next) =>
{
    if (c.Request.Path == "/favicon.ico" && c.RequestServices.GetRequiredService<Marka>().DiskYolu("firmaradar-48.png") is { } simge)
    {
        c.Response.ContentType = "image/png";
        c.Response.Headers.CacheControl = "public,max-age=3600";
        await c.Response.SendFileAsync(simge);
        return;
    }

    await next();
});

app.UseStaticFiles();

app.Use(async (c, next) =>
{
    var db = c.RequestServices.GetRequiredService<DatabaseInitializer>();
    var ready = await db.EnsureReadyAsync();

    if (c.Request.Path == "/saglik")
    {
        c.Response.StatusCode = ready ? 200 : 503;
        c.Response.ContentType = "text/plain; charset=utf-8";
        await c.Response.WriteAsync(ready ? "tamam" : db.Problem);
        return;
    }

    if (!ready)
    {
        await NotReadyPage.WriteAsync(c, db.Problem);
        return;
    }

    c.Response.Headers.CacheControl = "no-store";
    await next();
});

// Eski adresler (/SuperAdmin, /Account/Login…) yenilerine gider
app.Use(async (c, next) =>
{
    if (HttpMethods.IsGet(c.Request.Method) && Adresler.Yenisi(c.Request.Path) is { } yeni)
    {
        c.Response.Redirect(yeni + c.Request.QueryString);
        return;
    }

    await next();
});

app.UseRouting();
app.UseSession();

app.MapSiteDosyalari();
app.MapAdresler();

app.Run();

public partial class Program;

static class NotReadyPage
{
    public static async Task WriteAsync(HttpContext c, string reason)
    {
        // Durum kodu sayfası araya girip gövdeyi değiştirmesin
        if (c.Features.Get<IStatusCodePagesFeature>() is { } f) f.Enabled = false;
        c.Response.StatusCode = 503;
        c.Response.Headers.RetryAfter = "30";
        c.Response.ContentType = "text/html; charset=utf-8";
        await c.Response.WriteAsync($"<!DOCTYPE html><html lang=\"tr\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>FirmaRadar hazırlanıyor</title><body style=\"font-family:system-ui;max-width:32rem;margin:15vh auto;padding:0 1rem\"><h1>FirmaRadar hazırlanıyor</h1><p>{System.Net.WebUtility.HtmlEncode(reason)}</p></body></html>");
    }
}
