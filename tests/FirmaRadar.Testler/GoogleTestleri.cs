using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using FirmaRadar.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FirmaRadar.Testler;

/// <summary>Google ile giriş ve kayıt; Google'ın yanıtı sahtedir, akışın geri kalanı gerçektir.</summary>
public class GoogleTestleri(Ortam o) : IClassFixture<Ortam>
{
    private const string Istemci = "123-abc.apps.googleusercontent.com", Gizli = "gizli-deger-1";

    private static string Jwt(string nonce, string sub, string eposta, object? dogrulanmis = null, string aud = Istemci, string iss = "https://accounts.google.com", int dakika = 60)
    {
        var govde = JsonSerializer.Serialize(new { iss, aud, sub, email = eposta, email_verified = dogrulanmis ?? true, name = "Ayşe Işık", nonce, exp = DateTimeOffset.UtcNow.AddMinutes(dakika).ToUnixTimeSeconds() });
        return "x." + Convert.ToBase64String(Encoding.UTF8.GetBytes(govde)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".y";
    }

    private async Task<Tarayici> AcAsync(string kayit = "1")
    {
        var y = await o.YoneticiAsync();
        (string, string)[] alanlar = [("GoogleGirisId", Istemci), ("GoogleGirisGizli", Gizli)];
        await y.Gonder("/yonetim/ayarlar", kayit == "1" ? [.. alanlar, ("KayitAcik", "1")] : alanlar);
        o.Services.GetRequiredService<AttemptLimiter>().Reset("kayit:-");
        return y;
    }

    /// <summary>Düğmeye basar, Google'dan dönmüş gibi geri gelir.</summary>
    private async Task<HttpResponseMessage> Google(Tarayici t, string sub, string eposta, string? donus = null, string? state = null, Func<string, string>? jwt = null)
    {
        var git = await t.Al("/giris/google" + (donus == null ? "" : "?donus=" + Uri.EscapeDataString(donus)));
        Assert.StartsWith("https://accounts.google.com/", git.Headers.Location!.OriginalString);
        var q = HttpUtility.ParseQueryString(git.Headers.Location.Query);
        Assert.EndsWith("/giris/google/donus", q["redirect_uri"]);
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, JsonSerializer.Serialize(new { id_token = jwt?.Invoke(q["nonce"]!) ?? Jwt(q["nonce"]!, sub, eposta) }));
        return await t.Al($"/giris/google/donus?code=kod&state={state ?? q["state"]}");
    }

    private static string Yer(HttpResponseMessage y) => y.Headers.Location?.OriginalString ?? "";

    [Fact]
    public async Task Yeni_kisi_kayit_olur_sonra_tek_tikla_girer()
    {
        await AcAsync();
        var t = o.Ac();
        Assert.Contains("Google ile devam et", await t.Oku("/giris"));
        Assert.Contains("Google ile kayıt ol", await t.Oku("/kayit"));
        Assert.Equal("/kayit/google", Yer(await Google(t, "g-yeni", "Yeni@Test.co")));
        Assert.Contains("yeni@test.co", await t.Oku("/kayit/google"));
        Assert.Contains("Ayşe Işık", await t.Oku("/kayit/google"));

        Assert.Equal(HttpStatusCode.OK, (await t.Gonder("/kayit/google", ("companyName", "Google Ltd"), ("fullName", "Ayşe Işık"))).StatusCode);
        Assert.False(o.Db(d => d.AppUsers.Any(x => x.Email == "yeni@test.co"))); // şartlar onaylanmadı

        Assert.Equal("/panel", Yer(await t.Gonder("/kayit/google", ("companyName", "Google Ltd"), ("fullName", "Ayşe Işık"), ("terms", "true"), ("email", "baskasi@test.co"))));
        await t.Oku("/panel");
        var u = o.Db(d => d.AppUsers.Single(x => x.GoogleId == "g-yeni"));
        Assert.Equal("yeni@test.co", u.Email);
        Assert.NotNull(u.TermsAcceptedAt);
        Assert.Equal(14, o.Db(d => d.TenantSubscriptions.Single(x => x.TenantId == u.TenantId)).EndsAt!.Value.Subtract(DateTime.Now).TotalDays, 0.1);

        // Google e-postası sonradan değişse de aynı hesaba girer; istenen sayfa açılır
        Assert.Equal("/firmalar", Yer(await Google(o.Ac(), "g-yeni", "degisti@test.co", "/firmalar")));
        Assert.Equal("/panel", Yer(await Google(o.Ac(), "g-yeni", "yeni@test.co", "https://kotu.example")));

        // Şifresi yok: hiçbir şifreyle girilemez, panelden belirleyince girilir
        Assert.Contains("hatalı", WebUtility.HtmlDecode(await (await o.Ac().Gonder("/giris", ("email", "yeni@test.co"), ("password", u.PasswordHash))).Content.ReadAsStringAsync()));
        Assert.DoesNotContain("Mevcut şifre", await t.Oku("/sifre-degistir"));
        await t.Gonder("/sifre-degistir", ("newPassword", Ortam.Sifre));
        await o.GirisAsync("yeni@test.co");
        Assert.Contains("Mevcut şifre", await t.Oku("/sifre-degistir"));
    }

    [Fact]
    public async Task Ayni_epostali_hesap_sifre_sorulmadan_baglanmaz()
    {
        var (_, _, eposta) = await o.MusteriAsync();
        await AcAsync();
        var t = o.Ac();
        Assert.Equal("/giris/google/bagla", Yer(await Google(t, "g-bagla", eposta)));
        Assert.Equal("/giris", Yer(await t.Al("/panel")));
        Assert.Contains("Şifre hatalı", WebUtility.HtmlDecode(await (await t.Gonder("/giris/google/bagla", ("password", "yanlis"))).Content.ReadAsStringAsync()));
        Assert.Null(o.Db(d => d.AppUsers.Single(x => x.Email == eposta)).GoogleId);

        Assert.Equal("/panel", Yer(await t.Gonder("/giris/google/bagla", ("password", Ortam.Sifre))));
        Assert.Equal("/panel", Yer(await Google(o.Ac(), "g-bagla", eposta)));

        // Yönetici e-postayı değiştirince eski Google bağı kopar
        var u = o.Db(d => d.AppUsers.Single(x => x.Email == eposta));
        var y = await o.YoneticiAsync();
        (string, string)[] Form(string e) => [("userId", $"{u.Id}"), ("fullName", "Ayşe Işık"), ("email", e), ("isActive", "true")];
        await y.GonderSayfadan("/yonetim", "/yonetim/kullanici", Form(eposta));
        Assert.Equal("g-bagla", o.Db(d => d.AppUsers.Single(x => x.Id == u.Id)).GoogleId);
        await y.GonderSayfadan("/yonetim", "/yonetim/kullanici", Form("devir-" + eposta));
        Assert.Null(o.Db(d => d.AppUsers.Single(x => x.Id == u.Id)).GoogleId);
        o.Sql($"UPDATE AppUsers SET GoogleId = 'g-bagla' WHERE Id = {u.Id}");
        eposta = "devir-" + eposta;

        // Kapatılan müşteri Google ile de giremez
        o.Sql($"UPDATE Tenants SET IsActive = 0 WHERE Id = (SELECT TenantId FROM AppUsers WHERE Email = {eposta})");
        var k = o.Ac();
        Assert.Equal("/giris", Yer(await Google(k, "g-bagla", eposta)));
        Assert.Contains("kapalı", await k.Oku("/giris"));
    }

    [Fact]
    public async Task Bozuk_ya_da_sahte_donus_kabul_edilmez()
    {
        await AcAsync();
        Assert.Equal("/giris", Yer(await o.Ac().Al("/giris/google/donus?code=kod&state=x")));
        Assert.Equal("/giris", Yer(await Google(o.Ac(), "g-x", "x@test.co", state: "baska")));
        foreach (var jwt in new Func<string, string>[]
        {
            n => Jwt("baska", "g-x", "x@test.co"), n => Jwt(n, "g-x", "x@test.co", false), n => Jwt(n, "g-x", "x@test.co", aud: "baska"),
            n => Jwt(n, "g-x", "x@test.co", iss: "https://kotu.example"), n => Jwt(n, "g-x", "x@test.co", dakika: -5), _ => "bozuk"
        })
        {
            var t = o.Ac();
            Assert.Equal("/giris", Yer(await Google(t, "g-x", "x@test.co", jwt: jwt)));
            Assert.Contains("tamamlanamadı", await t.Oku("/giris"));
            Assert.Equal("/giris", Yer(await t.Al("/kayit/google")));
        }
    }

    [Fact]
    public async Task Kayit_kapaliysa_yeni_hesap_acilmaz()
    {
        await AcAsync("0");
        var t = o.Ac();
        Assert.Equal("/giris", Yer(await Google(t, "g-kapali", "kapali@test.co")));
        Assert.Contains("kayıtlı üyelik yok", await t.Oku("/giris"));
        Assert.Equal("/giris", Yer(await t.Al("/kayit/google")));
        await AcAsync();
    }

    [Fact]
    public async Task Ayar_yoksa_dugme_yok_gizli_anahtar_gorunmez()
    {
        using var bos = new Ortam();
        var y = await bos.YoneticiAsync();
        Assert.DoesNotContain("giris/google", await bos.Ac().Oku("/giris"));
        Assert.Equal("/giris", Yer(await bos.Ac().Al("/giris/google")));
        await y.Gonder("/yonetim/ayarlar", ("GoogleGirisId", "yanlis"), ("GoogleGirisGizli", Gizli), ("KayitAcik", "1"));
        Assert.Contains("ile bitmeli", await y.Oku("/yonetim/ayarlar"));

        await y.Gonder("/yonetim/ayarlar", ("GoogleGirisId", Istemci), ("GoogleGirisGizli", Gizli), ("KayitAcik", "1"));
        var sayfa = await y.Oku("/yonetim/ayarlar");
        Assert.Contains("/giris/google/donus", sayfa);
        Assert.DoesNotContain(Gizli, sayfa);
        Assert.StartsWith("enc:", bos.Db(d => d.SystemSettings.Single(x => x.Key == "GoogleGirisGizli")).Value);
        Assert.Contains("giris/google", await bos.Ac().Oku("/giris"));
    }
}
