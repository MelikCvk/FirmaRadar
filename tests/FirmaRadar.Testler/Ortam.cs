using System.Net;
using System.Text.RegularExpressions;
using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;

namespace FirmaRadar.Testler;

/// <summary>Uygulamayı boş bir klasörde, kendi veritabanıyla ayağa kaldırır. Google, SMS ve SMTP sahtedir.</summary>
public class Ortam : WebApplicationFactory<Program>
{
    private readonly string? _ortak;
    private readonly Lazy<string> _kendi = new(() => Directory.CreateTempSubdirectory("firmaradar-test").FullName);
    /// <summary>Başka bir ortamın klasörü verilirse o klasörü burası silmez; sahibi en son kapanır.</summary>
    public string Klasor { get => _ortak ?? _kendi.Value; init => _ortak = value; }
    public string Veritabani => Path.Combine(Klasor, "firmaradar.db");
    public SahteAg Siteler { get; } = new() { Yanit = (_, _) => (HttpStatusCode.OK, "<html></html>") };
    public SahteAg Ag { get; } = new();
    public List<MimeMessage> Mailler { get; } = [];
    public string? MailHatasi { get; set; }

    public const string YoneticiEposta = "yonetici@test.co", Sifre = "Guclu-Sifre-1";

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Production");
        b.UseSetting("VeriKlasoru", Klasor);
        b.UseSetting("GoogleApi:ApiKey", "test-anahtari");
        b.UseSetting("TopluGonderim:BeklemeMs", "5");
        b.ConfigureTestServices(s =>
        {
            s.ConfigureHttpClientDefaults(h => h.ConfigurePrimaryHttpMessageHandler(() => Ag));
            s.AddHttpClient(EmailFinder.ClientName).ConfigurePrimaryHttpMessageHandler(() => Siteler);
            s.AddSingleton(this);
            s.AddScoped<EmailService, SahtePosta>();
        });
    }

    public Tarayici Ac() => new(CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") }));

    public T Db<T>(Func<AppDbContext, T> f)
    {
        using var s = Services.CreateScope();
        return f(s.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public void Sql(FormattableString sql) => Db(d => d.Database.ExecuteSqlInterpolated(sql));

    public string KurulumKodu => File.ReadAllText(Path.Combine(Klasor, "kurulum-kodu.txt"));

    public async Task<Tarayici> YoneticiAsync()
    {
        _ = Services;
        if (Db(d => !d.AppUsers.Any(x => x.Role == "SuperAdmin" && x.IsActive)))
            await Ac().Gonder("/kurulum", ("code", KurulumKodu), ("fullName", "Yönetici"), ("email", YoneticiEposta), ("password", Sifre));
        return await GirisAsync(YoneticiEposta);
    }

    public async Task<Tarayici> GirisAsync(string eposta, string sifre = Sifre)
    {
        var t = Ac();
        var y = await t.Gonder("/giris", ("email", eposta), ("password", sifre));
        Assert.Equal(HttpStatusCode.Redirect, y.StatusCode);
        return t;
    }

    /// <summary>Kayıt formundan yeni müşteri açar, ücretli pakete alır ve giriş yapar.</summary>
    public async Task<(Tarayici T, int Id, string Eposta)> MusteriAsync(string paket = "Starter")
    {
        await YoneticiAsync();
        Services.GetRequiredService<AttemptLimiter>().Reset("kayit:-");
        var eposta = $"{Guid.NewGuid():N}@test.co";
        var y = await Ac().Gonder("/kayit", ("companyName", "Müşteri & Ortakları"), ("fullName", "Ayşe Işık"), ("email", eposta), ("password", Sifre), ("terms", "true"));
        Assert.Equal("/giris", y.Headers.Location?.OriginalString);
        var id = Db(d => d.AppUsers.Single(x => x.Email == eposta).TenantId!.Value);
        Sql($"UPDATE Tenants SET PackageName = {paket} WHERE Id = {id}");
        return (await GirisAsync(eposta), id, eposta);
    }

    public int Firma(int musteri, string ad = "Deneme Ltd", string? telefon = "0532 111 22 33", string? eposta = "firma@ornek.com") => Db(d =>
    {
        var l = new Lead { TenantId = musteri, CompanyName = ad, Phone = telefon, Email = eposta };
        d.Leads.Add(l);
        d.SaveChanges();
        return l.Id;
    });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        SqliteConnection.ClearAllPools();
        if (_ortak == null && Directory.Exists(Klasor)) Directory.Delete(Klasor, true);
    }
}

public class SahtePosta(Ortam o) : EmailService
{
    public override Task<string> SendAsync(TenantMailSetting setting, MimeMessage message)
    {
        if (o.MailHatasi != null) throw new InvalidOperationException(o.MailHatasi);
        lock (o.Mailler) o.Mailler.Add(message);
        return Task.FromResult("250 Ok: sira-no-1");
    }
}

public class SahteAg : HttpMessageHandler
{
    public List<(string Adres, string Govde)> Istekler { get; } = [];
    public Func<string, string, (HttpStatusCode, string)> Yanit { get; set; } = (_, _) => (HttpStatusCode.OK, "00 123");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken iptal)
    {
        var govde = r.Content == null ? "" : await r.Content.ReadAsStringAsync(iptal);
        lock (Istekler) Istekler.Add((r.RequestUri!.AbsoluteUri, govde));
        var (kod, metin) = Yanit(r.RequestUri!.AbsoluteUri, govde);
        return new HttpResponseMessage(kod) { Content = new StringContent(metin) };
    }
}

/// <summary>Çerezleri tutar, formları sayfadaki gerçek güvenlik koduyla gönderir.</summary>
public class Tarayici(HttpClient c)
{
    public Task<HttpResponseMessage> Al(string yol) => c.GetAsync(yol);

    public async Task<string> Oku(string yol)
    {
        var y = await c.GetAsync(yol);
        Assert.True(y.StatusCode == HttpStatusCode.OK, $"{yol} → {(int)y.StatusCode} {y.Headers.Location}");
        return WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync());
    }

    public Task<HttpResponseMessage> Gonder(string yol, params (string, string)[] alanlar) => GonderSayfadan(yol, yol, alanlar);

    public async Task<HttpResponseMessage> GonderSayfadan(string sayfa, string yol, params (string, string)[] alanlar)
    {
        var html = await (await c.GetAsync(sayfa)).Content.ReadAsStringAsync();
        var kod = Regex.Match(html, "__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        return await GonderHam(yol, [.. alanlar, ("__RequestVerificationToken", kod)]);
    }

    public Task<HttpResponseMessage> GonderHam(string yol, params (string, string)[] alanlar) =>
        c.PostAsync(yol, new FormUrlEncodedContent(alanlar.Select(x => KeyValuePair.Create(x.Item1, x.Item2))));
}
