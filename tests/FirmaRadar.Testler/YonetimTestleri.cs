using System.Net;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FirmaRadar.Testler;

/// <summary>Çöp kutusu, havale, marka, site içeriği ve arama motoru dosyaları.</summary>
public class YonetimTestleri(Ortam o) : IClassFixture<Ortam>
{
    private static Task Ayarla(Tarayici y, params (string, string)[] a) => y.GonderSayfadan("/yonetim/ayarlar", "/yonetim/ayarlar", a);

    [Fact]
    public async Task Silinen_firma_cop_kutusuna_gider_geri_gelir_baskasi_dokunamaz()
    {
        var (t, id, _) = await o.MusteriAsync();
        var firma = o.Firma(id, "Çöpteki Firma");
        await t.GonderSayfadan("/firmalar", "/firmalar/sil", ("id", $"{firma}"));
        Assert.DoesNotContain("Çöpteki Firma", await t.Oku("/firmalar"));
        Assert.Contains("Çöpteki Firma", await t.Oku("/firmalar/cop-kutusu"));

        var (baska, baskaId, _) = await o.MusteriAsync();
        o.Firma(baskaId);
        Assert.DoesNotContain("Çöpteki Firma", await baska.Oku("/firmalar/cop-kutusu"));
        foreach (var eylem in new[] { "geri-al", "kalici-sil" })
            await baska.GonderSayfadan("/firmalar", $"/firmalar/{eylem}", ("id", $"{firma}"));
        Assert.NotNull(o.Db(d => d.Leads.IgnoreQueryFilters().Single(x => x.Id == firma).DeletedAt));

        // Hak doluyken geri alma sınırı delmez
        var sinir = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Starter").LeadLimit);
        o.Sql($"UPDATE SubscriptionPlans SET LeadLimit = 0 WHERE PlanName = 'Starter'");
        await t.GonderSayfadan("/firmalar/cop-kutusu", "/firmalar/geri-al", ("id", $"{firma}"));
        o.Sql($"UPDATE SubscriptionPlans SET LeadLimit = {sinir} WHERE PlanName = 'Starter'");
        Assert.NotNull(o.Db(d => d.Leads.IgnoreQueryFilters().Single(x => x.Id == firma).DeletedAt));

        await t.GonderSayfadan("/firmalar/cop-kutusu", "/firmalar/geri-al", ("id", $"{firma}"));
        Assert.Contains("Çöpteki Firma", await t.Oku("/firmalar"));
    }

    [Fact]
    public async Task Havale_siparisi_onaylaninca_paket_bir_kez_acilir()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, id, _) = await o.MusteriAsync();
        o.Sql($"UPDATE TenantSubscriptions SET EndsAt = {DateTime.Now.AddDays(-1)} WHERE TenantId = {id}");
        await t.GonderSayfadan("/paketim", "/paketim/havale", ("planId", "2"), ("terms", "true"));
        Assert.Equal(0, o.Db(d => d.PaymentOrders.Count())); // havale bilgisi girilmeden kapalı

        await Ayarla(y, ("KayitAcik", "1"), ("HavaleAlici", "Deneme"), ("HavaleIban", "TR11 0000 0000 0000 0000 0000 00"));
        Assert.Contains("IBAN hatalı", await y.Oku("/yonetim/ayarlar"));
        await Ayarla(y, ("KayitAcik", "1"), ("HavaleAlici", "Deneme"), ("HavaleIban", "TR33 0006 1005 1978 6457 8413 26"));

        var pro = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Pro").Id);
        await t.GonderSayfadan("/paketim", "/paketim/havale", ("planId", $"{pro}"));
        Assert.Equal(0, o.Db(d => d.PaymentOrders.Count())); // sözleşme onayı yok
        for (var i = 0; i < 2; i++) await t.GonderSayfadan("/paketim", "/paketim/havale", ("planId", $"{pro}"), ("terms", "true"));
        var s = o.Db(d => d.PaymentOrders.Single());
        var sayfa = await t.Oku("/paketim/havale/" + s.OrderNo);
        Assert.Contains("TR33 0006 1005", sayfa);
        Assert.Contains(s.OrderNo, sayfa);

        var (baska, _, _) = await o.MusteriAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await baska.Al("/paketim/havale/" + s.OrderNo)).StatusCode);
        await t.GonderSayfadan("/paketim/havale/" + s.OrderNo, "/yonetim/havale-onay", ("id", $"{s.Id}")); // müşteri kendi onaylayamaz
        Assert.Equal(PaymentOrder.Pending, o.Db(d => d.PaymentOrders.Single().Status));

        await t.GonderSayfadan("/paketim/havale/" + s.OrderNo, "/paketim/havale-bildir", ("id", s.OrderNo));
        Assert.Contains("Ödedim dedi", await y.Oku("/yonetim"));
        for (var i = 0; i < 2; i++) await y.GonderSayfadan("/yonetim", "/yonetim/havale-onay", ("id", $"{s.Id}"));
        Assert.Equal("Pro", o.Db(d => d.Tenants.Single(x => x.Id == id).PackageName));
        var bitis = o.Db(d => d.TenantSubscriptions.Where(x => x.TenantId == id && x.IsActive).Max(x => x.EndsAt))!.Value;
        Assert.InRange((bitis - DateTime.Now).TotalDays, 27, 32);
        await t.Oku("/panel");
    }

    [Fact]
    public async Task Marka_ve_icerik_panelden_degisir_her_yere_yansir()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        await y.GonderSayfadan("/yonetim/marka", "/yonetim/marka", ("MarkaAdi", "Yeni <Ad>"), ("Slogan", "Deneme slogan"), ("Renk", "#1144AA"), ("YaziTipi", "Manrope"), ("BakimBaslik", "Az sonra"));
        foreach (var yol in new[] { "/", "/giris", "/sifremi-unuttum", "/gizlilik", "/iletisim" })
        {
            var s = await o.Ac().Al(yol) is { StatusCode: HttpStatusCode.OK } r ? await r.Content.ReadAsStringAsync() : null;
            if (s == null) continue; // şifre sıfırlama, sistem maili yokken kapalıdır
            Assert.Contains("--marka:#1144AA", s);
            Assert.Contains("Yeni &lt;Ad&gt;", s);
            Assert.DoesNotContain("<Ad>", s);
        }
        Assert.Contains("Yeni", await o.Ac().Oku("/firmaradar.webmanifest"));
        var bakim = File.ReadAllText(Path.Combine(o.Klasor, "bakim.htm"));
        Assert.Contains("Az sonra", bakim);
        Assert.Contains("</html>", bakim);
        Assert.DoesNotContain("{{", bakim);

        await y.GonderSayfadan("/yonetim/marka", "/yonetim/marka", ("MarkaAdi", "Soluk"), ("Renk", "#FFFF99"));
        Assert.Contains("okunmuyor", await y.Oku("/yonetim/marka"));
        Assert.Contains("--marka:#1144AA", await o.Ac().Oku("/giris"));

        await y.GonderSayfadan("/yonetim/icerik", "/yonetim/icerik", ("HeroBaslik", "Özel başlık"), ("Sss", "Tek soru? | Tek cevap."), ("SssAcik", "1"));
        var ana = WebUtility.HtmlDecode(await o.Ac().Oku("/"));
        Assert.Contains("Özel başlık", ana);
        Assert.Contains("Tek cevap.", ana);
        Assert.DoesNotContain("id=\"nasil\"", ana); // kapatılan bölüm
        Assert.Contains("--marka:#1144AA", ana); // içerik kaydı markayı silmez
        Assert.Equal(HttpStatusCode.NotFound, (await o.Ac().Al("/marka/..%2Fayarlar.json")).StatusCode);
    }

    [Fact]
    public async Task Marka_gorseli_icerigine_gore_denetlenir()
    {
        await using var o = new Ortam();
        var marka = o.Services.GetRequiredService<Marka>();
        static IFormFile Dosya(string ad, byte[] b) => new FormFile(new MemoryStream(b), 0, b.Length, "gorsel", ad);
        static byte[] Png(int en, int boy)
        {
            var b = new byte[100];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16), en);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(20), boy);
            return b;
        }
        Assert.NotNull(await marka.GorselleriKaydetAsync([Dosya("logo.png", new byte[100])]));
        Assert.NotNull(await marka.GorselleriKaydetAsync([Dosya("logo.png", Png(10, 10))]));
        Assert.NotNull(await marka.GorselleriKaydetAsync([Dosya("web.config", Png(512, 512))]));
        Assert.False(marka.LogoYuklu);
        Assert.Null(await marka.GorselleriKaydetAsync([Dosya("logo.png", Png(512, 512))]));
        Assert.True(marka.LogoYuklu);
        Assert.Equal("image/png", (await o.Ac().Al(marka.Adres("logo.png"))).Content.Headers.ContentType?.MediaType);
        marka.Sifirla();
        Assert.False(marka.LogoYuklu);
    }

    [Fact]
    public async Task Arama_motoru_dosyalari_ve_konu_sayfalari_dogru()
    {
        await o.YoneticiAsync();
        Assert.Contains("Sitemap: https://localhost/sitemap.xml", await o.Ac().Oku("/robots.txt"));
        var harita = await o.Ac().Oku("/sitemap.xml");
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(harita, "<loc>https://localhost(.*?)</loc>"))
        {
            var s = await o.Ac().Oku(m.Groups[1].Value);
            if (m.Groups[1].Value != "/kayit") Assert.Contains("rel=\"canonical\" href=\"https://localhost" + m.Groups[1].Value + "\"", s);
        }
        Assert.Contains("/konu/firma-bulma-programi", harita);
        Assert.Equal(HttpStatusCode.NotFound, (await o.Ac().Al("/konu/yok")).StatusCode);
        Assert.Contains("noindex", await o.Ac().Oku("/giris"));
    }

    [Fact]
    public async Task Gizlenen_paket_satista_gorunmez()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var p = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Enterprise"));
        Assert.Contains("Enterprise", await o.Ac().Oku("/"));
        await y.GonderSayfadan("/yonetim", $"/yonetim/paket/{p.Id}", ("leadLimit", "0"), ("searchLimit", "2000"), ("mailLimit", "0"), ("smsLimit", "0"), ("monthlyPrice", "4999"), ("isVisible", "false"));
        Assert.DoesNotContain("Enterprise", await o.Ac().Oku("/"));
        Assert.Contains("Enterprise", await y.Oku("/yonetim"));
    }
}
