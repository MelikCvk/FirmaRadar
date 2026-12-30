using System.Net;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FirmaRadar.Testler;

/// <summary>Yöneticinin firmalarını sitesine ve sektörüne göre alanlara ayırma.</summary>
public class AlanTestleri
{
    private const string Dolgu = "<p>Yirmi yıldır aynı mahallede, taze malzemeyle ve güler yüzle hizmet veriyoruz. Ailece gelebileceğiniz sıcak bir ortam, geniş bahçe ve ücretsiz otopark sizi bekliyor. Bize her gün ulaşabilirsiniz.</p>";

    [Theory]
    [InlineData("<a href='/hakkimizda'>Hakkımızda</a>", "", true)]
    [InlineData("<ul class='menu qr-menu'><li class='menu-item'><a href='/'>Ana Sayfa</a></li></ul><button aria-label='Menü'></button>", "", true)] // site gezinme menüsü sayılmaz
    [InlineData("<link href='/wp-content/plugins/menu/menu.css'><script>var qr='qr menü'</script>", "", true)]
    [InlineData("<a href='/menu'>Menü</a>", "menu", true)]
    [InlineData("<a href='/dosyalar/menu.pdf'>Menümüz</a>", "menu", true)]
    [InlineData("<a href='/qr'>QR Menü</a>", "qr", true)]
    [InlineData("<p>KAREKOD MENÜ ile sipariş verin</p>", "qr", true)]
    [InlineData("<a href='https://menu.kafe.com/'>Lezzetler</a>", "qr", true)]
    [InlineData("<a href='https://baska-servis.com/kafe'>Menümüz</a>", "qr", true)]
    [InlineData("<a href='https://instagram.com/kafemenu'>Menü</a>", "", true)]
    [InlineData("<a href='/online-randevu'>Hemen başlayın</a>", "randevu", true)]
    [InlineData("<a href='https://kafe.kolayrandevu.com/x'>Yer ayırt</a>", "randevu", true)]
    [InlineData("<a href='tel:02120000000'>Randevu al</a><p>Randevu için arayın</p>", "", true)] // telefon, online randevu değil
    [InlineData("<a href='https://wa.me/90532'>Randevu al</a>", "", true)]
    public void Sayfada_ne_oldugu_taninir(string govde, string beklenen, bool okunur)
    {
        var b = SiteAnalizi.Bak($"<html><body>{Dolgu}{govde}</body></html>", new Uri("https://kafe.com/"));
        Assert.Equal((beklenen, okunur), (string.Join(',', b.Isaretler.Where(x => beklenen != "qr" || x == "qr").Order()), b.Okunur));
    }

    [Theory]
    [InlineData("<div id='root'></div><script src='app.js'></script>")] // kodla çizilen sayfa
    [InlineData("<h1>Sitemiz yapım aşamasında</h1><p>Çok yakında yeni yüzümüzle karşınızdayız. Lütfen daha sonra tekrar ziyaret edin. İlginiz için teşekkür ederiz, görüşmek dileğiyle. Sevgi ve saygılarımızla, ekibimiz sizi bekliyor.</p>")]
    [InlineData("")]
    public void Okunamayan_sayfa_icin_yok_denmez(string govde) => Assert.False(SiteAnalizi.Bak(govde, new Uri("https://kafe.com/")).Okunur);

    [Theory]
    [InlineData("Restoran", "X", "qrmenu")]
    [InlineData("Pastane / Fırın", "X", "qrmenu")]
    [InlineData("Kuaför", "X", "randevu")]
    [InlineData("Diş Kliniği", "X", "randevu")]
    [InlineData("Spa / Masaj Salonu", "X", "randevu")]
    [InlineData("Gıda Toptancısı", "Kahve Dünyam", null)]
    [InlineData("Oto Servis", "X", null)]
    [InlineData("Parfümeri / Kozmetik Mağazası", "X", null)]
    [InlineData(null, "IŞIK KAFE", "qrmenu")]
    [InlineData(null, "Ayşe Güzellik Salonu", "randevu")]
    [InlineData(null, "Yılmaz Dış Cephe", null)]
    public void Urun_sektorden_bulunur(string? sektor, string ad, string? beklenen) => Assert.Equal(beklenen, FirmaAlani.Urun(new Lead { Sector = sektor, CompanyName = ad }));

    [Fact]
    public async Task Yoneticinin_firmalari_kendiliginden_alanlara_ayrilir()
    {
        await using var o = new Ortam();
        o.Siteler.Yanit = (adres, _) => new Uri(adres) switch
        {
            { Host: "qrli.com", AbsolutePath: "/" } => (HttpStatusCode.OK, Dolgu + "<a href='/menu'>Menü</a>"),
            { Host: "qrli.com", AbsolutePath: "/menu" } => (HttpStatusCode.OK, "<h1>QR Menü</h1>"), // ancak menü sayfasında yazıyor
            { Host: "menulu.com", AbsolutePath: "/" } => (HttpStatusCode.OK, Dolgu + "<a href='/menu'>Menü</a>"),
            { Host: "menulu.com" } => (HttpStatusCode.OK, Dolgu),
            { Host: "salon.com" } => (HttpStatusCode.OK, Dolgu),
            { Host: "oto.com" } => (HttpStatusCode.OK, Dolgu),
            _ => (HttpStatusCode.Forbidden, "")
        };
        var y = await o.YoneticiAsync();
        var (t, musteri, _) = await o.MusteriAsync();
        int Ekle(string ad, string? sektor, string? site, int? hesap = null) => o.Db(d => { var l = new Lead { CompanyName = ad, Sector = sektor, Website = site, TenantId = hesap, Email = ad.Split(' ')[0].ToLowerInvariant() + "@ornek.com", Phone = "0532 000 00 " + d.Leads.Count().ToString("00") }; d.Leads.Add(l); d.SaveChanges(); return l.Id; });
        var qrli = Ekle("Bir Kafe", "Kafe", "qrli.com");
        var menulu = Ekle("Iki Kafe", "Kafe", "menulu.com");
        var sitesiz = Ekle("Uc Kafe", "Kafe", null);
        var insta = Ekle("Dort Kafe", "Kafe", "https://www.instagram.com/dort");
        var kapali = Ekle("Bes Kafe", "Kafe", "kapali.com");
        var salon = Ekle("Alti Salon", "Kuaför", "salon.com");
        var oto = Ekle("Yedi Oto", "Oto Servis", "oto.com");
        var yabanci = Ekle("Sekiz Kafe", "Kafe", "menulu.com", musteri);

        async Task Bekle() { o.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<SiteAnalizi>().Single().Wake(); for (var i = 0; i < 100 && o.Db(d => d.Leads.Any(x => x.TenantId == null && x.SiteState == null && x.Website != null)); i++) await Task.Delay(100); }
        string Kod(int id) => FirmaAlani.Kod(o.Db(d => d.Leads.Single(x => x.Id == id)));
        await Bekle();
        Assert.Equal(["qr-var", "qr-yok", "qr-ikisiyok", "qr-ikisiyok", "elle", "randevu-yok", "diger-siteli"], new[] { qrli, menulu, sitesiz, insta, kapali, salon, oto }.Select(Kod));
        Assert.Null(o.Db(d => d.Leads.Single(x => x.Id == yabanci).SiteState)); // müşterinin firmasına bakılmaz

        async Task<string> Liste(string yol) { var s = WebUtility.HtmlDecode(await y.Oku(yol)); return s.Split("<table")[1].Split("</table>")[0]; }
        var liste = await Liste("/firmalar?alan=qr-yok");
        Assert.Contains("Iki Kafe", liste);
        Assert.Contains("(menü sayfası var)", liste);
        foreach (var yok in new[] { "Bir Kafe", "Uc Kafe", "Alti Salon", "Sekiz Kafe" }) Assert.DoesNotContain(yok, liste);
        Assert.Contains("Iki Kafe", await y.Oku("/firmalar/excel?alan=qr-yok"));
        Assert.DoesNotContain("Bir Kafe", await y.Oku("/firmalar/excel?alan=qr-yok"));

        // Gönderim ekranı: yalnız o alan gelir, ürünü yazar; QR menüsü olan seçilse bile işaretli gelmez
        async Task<string> Sira(string yol) => WebUtility.HtmlDecode(await y.Oku(yol)).Split("id=\"tmListe\"")[1].Split("</ol>")[0];
        var salonlar = await Sira("/tek-mail?alan=randevu-yok");
        Assert.Contains("data-urun=\"randevu\"", salonlar);
        Assert.DoesNotContain("Kafe", salonlar);
        Assert.DoesNotContain("checked", await Sira($"/tek-mail?firmalar={qrli}"));
        Assert.Contains("checked", await Sira($"/tek-mail?firmalar={menulu}"));
        Assert.Contains("data-site='0'", (await Sira($"/tek-mail?firmalar={insta}")).Replace("&#x27;", "'"));

        // Panel: yazılacak alanlar bağlantısıyla; belirsiz ve ürünü olanlar burada çıkmaz. Müşteride bölüm hiç yok
        var panel = WebUtility.HtmlDecode(await y.Oku("/panel"));
        Assert.Contains("/tek-mail?alan=qr-yok", panel);
        Assert.Contains("/tek-mail?alan=qr-ikisiyok", panel);
        foreach (var yok in new[] { "alan=elle", "alan=qr-var", "alan=diger-siteli" }) Assert.DoesNotContain(yok, panel);
        Assert.DoesNotContain("bgAlan", await t.Oku("/panel"));

        // Elle düzeltme ve yeniden bakma
        Task<HttpResponseMessage> Ata(Tarayici k, int id, string secim) => k.GonderSayfadan("/firmalar/ekle", "/firmalar/alan", ("firmalar", $"{id}"), ("secim", secim), ("alan", "elle"));
        Assert.Equal("/firmalar?alan=elle", (await Ata(y, kapali, "eksik")).Headers.Location?.OriginalString);
        Assert.Equal("qr-yok", Kod(kapali));
        await Ata(y, kapali, "var"); Assert.Equal("qr-var", Kod(kapali));
        await Ata(y, kapali, "sitesiz"); Assert.Equal("qr-ikisiyok", Kod(kapali));
        await Ata(y, kapali, "tekrar"); await Bekle(); Assert.Equal("elle", Kod(kapali));

        // Müşteri bu işi göremez, yapamaz; ekranları eskisi gibi
        Assert.Equal(HttpStatusCode.NotFound, (await Ata(t, kapali, "var")).StatusCode);
        foreach (var yol in new[] { "/firmalar", "/tek-mail", "/whatsapp" }) { var s = await t.Oku(yol); Assert.DoesNotContain("name=\"alan\" class", s); Assert.DoesNotContain("class=\"alanlar\"", s); Assert.DoesNotContain("alan-ad", s); }
    }
}
