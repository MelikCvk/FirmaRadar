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
        await t.GonderSayfadan("/firmalar/ekle", "/firmalar/sil", ("id", $"{firma}"));
        Assert.DoesNotContain("Çöpteki Firma", await t.Oku("/firmalar"));
        Assert.Contains("Çöpteki Firma", await t.Oku("/firmalar/cop-kutusu"));

        var (baska, baskaId, _) = await o.MusteriAsync();
        o.Firma(baskaId);
        Assert.DoesNotContain("Çöpteki Firma", await baska.Oku("/firmalar/cop-kutusu"));
        foreach (var eylem in new[] { "geri-al", "kalici-sil" })
            await baska.GonderSayfadan("/firmalar/ekle", $"/firmalar/{eylem}", ("id", $"{firma}"));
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

    private static (string, string)[] Tasarim(string ad, string renk = "#114488") =>
        [("TemplateName", ad), ("Subject", "{FirmaAdi} için"), ("Body", "Merhaba {FirmaAdi},\n\n- Birinci\n- İkinci\n\nHoşça kalın."), ("IsDesigned", "true"), ("Heading", "Başlık {FirmaAdi}"),
         ("Color", renk), ("ButtonText", "İncele"), ("ButtonUrl", "https://ornek.com/?a=1&b=2"), ("LogoUrl", "/mail/qrmenu.png")];

    [Fact]
    public async Task Tasarimli_mail_logo_liste_ve_dugmeyle_gider_duz_kopyasi_da_olur()
    {
        await using var o = new Ortam();
        var (t, id, eposta) = await o.MusteriAsync();
        await t.Gonder("/ayarlar/mail", ("SmtpHost", "smtp.test.co"), ("SmtpPort", "587"), ("MailAddress", "satis@test.co"), ("MailPassword", "x"), ("SenderName", "Test Satış"));
        await t.Gonder("/mail-sablonlari/ekle", Tasarim("Soluk", "#FFEE88"));
        Assert.False(o.Db(d => d.MailTemplates.Any(x => x.TemplateName == "Soluk"))); // okunmayan renk
        await t.Gonder("/mail-sablonlari/ekle", Tasarim("Tasarımım"));
        var s = o.Db(d => d.MailTemplates.Single(x => x.TemplateName == "Tasarımım"));
        var firma = o.Firma(id, "Ali & Veli <Kafe>");
        await t.GonderSayfadan("/mail", "/mail/gonder", ("leadId", $"{firma}"), ("templateId", $"{s.Id}"), ("subject", s.Subject), ("body", s.Body));

        var m = o.Mailler.Single();
        var html = m.HtmlBody;
        Assert.DoesNotContain("<Kafe>", html);
        Assert.Contains("Başlık Ali & Veli <Kafe>", WebUtility.HtmlDecode(html));
        Assert.Contains("/mail/qrmenu.png", html);
        Assert.DoesNotContain("src=\"/mail", html); // görsel adresi tam olmalı
        Assert.Equal(2, html.Split("&#10003;").Length - 1);
        Assert.Contains("https://ornek.com/?a=1&amp;b=2", html);
        Assert.Contains("listeden çıkabilirsiniz", html);
        Assert.Contains("Merhaba Ali & Veli <Kafe>", m.TextBody);
        Assert.Contains("İncele: https://ornek.com", m.TextBody);

        // Başka hesabın şablon tasarımı kullanılamaz; metin düz gider
        var (baska, baskaId, _) = await o.MusteriAsync();
        await baska.Gonder("/ayarlar/mail", ("SmtpHost", "smtp.test.co"), ("SmtpPort", "587"), ("MailAddress", "b@test.co"), ("MailPassword", "x"), ("SenderName", "B"));
        await baska.GonderSayfadan("/mail", "/mail/gonder", ("leadId", $"{o.Firma(baskaId)}"), ("templateId", $"{s.Id}"), ("subject", "k"), ("body", "düz"));
        Assert.DoesNotContain("qrmenu", o.Mailler[1].HtmlBody);

        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/deneme", ("id", $"{s.Id}"));
        Assert.Equal(eposta, o.Mailler[2].To.Mailboxes.Single().Address);
        Assert.Equal("satis@test.co", o.Mailler[2].From.Mailboxes.Single().Address);
        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/deneme", ("id", $"{s.Id}"), ("to", "yabanci@ornek.com"));
        Assert.Equal(eposta, o.Mailler[3].To.Mailboxes.Single().Address); // müşteri başkasına deneme yollayamaz
        Assert.Contains("Birinci", await (await t.GonderSayfadan("/mail", "/mail-sablonlari/onizle", ("templateId", $"{s.Id}"), ("body", s.Body))).Content.ReadAsStringAsync());
        // Listeden önizleme: metin de kayıtlı şablondan gelir. Firma verilirse onun adıyla dolar, başkasının firması kullanılmaz
        Assert.Contains("Birinci", await (await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/onizle", ("templateId", $"{s.Id}"))).Content.ReadAsStringAsync());
        var (_, yabanci, _) = await o.MusteriAsync();
        foreach (var (no, ad) in new[] { (o.Firma(id, "Bizim Kafe"), "Bizim Kafe"), (o.Firma(yabanci, "Yabancı Kafe"), "Örnek Firma") })
            Assert.Contains($"[{ad}]", WebUtility.HtmlDecode(await (await t.GonderSayfadan("/mail", "/mail-sablonlari/onizle", ("leadId", $"{no}"), ("body", "[{FirmaAdi}]"))).Content.ReadAsStringAsync()));
        // Mail ekranından kaydedilen kopya tasarımını korur
        await t.GonderSayfadan("/mail", "/mail-sablonlari/mailden", ("templateId", $"{s.Id}"), ("templateName", "Yeni hali"), ("subject", "K"), ("body", "Yeni metin"));
        var yeni = o.Db(d => d.MailTemplates.Single(x => x.TenantId == id && x.TemplateName == "Yeni hali"));
        Assert.Equal((true, s.Heading, s.Color, s.ButtonUrl, "Yeni metin", false), (yeni.IsDesigned, yeni.Heading, yeni.Color, yeni.ButtonUrl, yeni.Body, yeni.IsSystemTemplate));
        Assert.Matches($"value=\"{yeni.Id}\" selected", await t.Oku($"/mail?sablon={yeni.Id}"));
    }

    [Fact]
    public async Task Urun_tasarimlarini_yalniz_yonetici_gorur_secilen_hesaba_kopyalar()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, id, _) = await o.MusteriAsync();
        var urun = ProductMailTemplates.All();
        Assert.All(urun, x => Assert.Null(MailDesign.Validate(x)));
        Assert.Contains("QR Menü Tanıtımı", WebUtility.HtmlDecode(await y.Oku("/mail-sablonlari")));
        Assert.DoesNotContain("QR Menü Tanıtımı", WebUtility.HtmlDecode(await t.Oku("/mail-sablonlari")));
        var kaynak = o.Db(d => d.MailTemplates.First(x => x.TemplateName == "QR Menü Tanıtımı").Id);
        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/kopyala", ("id", $"{kaynak}"));
        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/kopyala");
        Assert.Equal(0, o.Db(d => d.MailTemplates.Count(x => x.TenantId == id)));
        for (var i = 0; i < 2; i++) await y.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/kopyala", ("tenantId", $"{id}"));
        Assert.Equal(urun.Length, o.Db(d => d.MailTemplates.Count(x => x.TenantId == id)));
        o.Firma(id);
        Assert.Contains("QR Menü Tanıtımı", WebUtility.HtmlDecode(await t.Oku("/mail")));
        foreach (var x in urun)
            foreach (var g in new[] { x.LogoUrl, x.ImageUrl }.Where(g => g != null)) Assert.Equal(HttpStatusCode.OK, (await o.Ac().Al(g!)).StatusCode);
    }

    [Fact]
    public async Task Yeni_tanitim_metni_yalniz_degistirilmemis_yonetici_tasarimina_yazilir()
    {
        await using var o = new Ortam();
        await o.YoneticiAsync();
        var (_, id, _) = await o.MusteriAsync();
        var yeni = ProductMailTemplates.All()[0];
        int Ekle(MailTemplate x, string ad, int? hesap, Action<MailTemplate>? degistir = null)
        {
            (x.TemplateName, x.TenantId) = (ad, hesap);
            degistir?.Invoke(x);
            return o.Db(d => { d.MailTemplates.Add(x); d.SaveChanges(); return x.Id; });
        }

        var ilk = Ekle(ProductMailTemplates.Previous()[0], "ilk", null);
        var samimi = Ekle(ProductMailTemplates.PreviousWarm()[0], "samimi", null, x => x.Subject = "Kendi konum");
        var kazanc = Ekle(ProductMailTemplates.PreviousBenefit()[0], "kazanc", null);
        var elle = Ekle(ProductMailTemplates.PreviousWarm()[0], "elle", null, x => x.Body += " elle");
        var musteri = Ekle(ProductMailTemplates.PreviousWarm()[0], "musteri", id);
        o.Db(d => { d.SystemSettings.Remove(d.SystemSettings.Single(x => x.Key == ProductMailTemplates.BenefitKey)); return d.SaveChanges(); });
        Assert.True(await ActivatorUtilities.CreateInstance<DatabaseInitializer>(o.Services).EnsureReadyAsync());

        MailTemplate Oku(int no) => o.Db(d => d.MailTemplates.Single(x => x.Id == no));
        Assert.Equal((yeni.Subject, yeni.Heading, yeni.Body, yeni.ButtonUrl), (Oku(ilk).Subject, Oku(ilk).Heading, Oku(ilk).Body, Oku(ilk).ButtonUrl));
        Assert.NotEqual(yeni.Body, ProductMailTemplates.PreviousBenefit()[0].Body);
        Assert.Equal((yeni.Subject, yeni.Heading, yeni.Body), (Oku(kazanc).Subject, Oku(kazanc).Heading, Oku(kazanc).Body));
        Assert.Equal(("Kendi konum", yeni.Body), (Oku(samimi).Subject, Oku(samimi).Body));
        Assert.EndsWith(" elle", Oku(elle).Body);
        Assert.Equal(ProductMailTemplates.PreviousWarm()[0].Body, Oku(musteri).Body);
    }

    [Theory]
    [InlineData("<p>bilgi [at] firma [dot] com</p>")]
    [InlineData("<p>bilgi(at)firma.com</p>")]
    [InlineData("<script>{\"email\":\"bilgi\\u0040firma.com\"}</script>")]
    [InlineData("<a href='mailto:bilgi%40firma.com'>yaz</a>")]
    [InlineData("&#98;ilgi&#64;firma.com <img src='logo@2x.png'>")]
    public void Gizlenmis_adresler_okunur(string html) => Assert.Equal("bilgi@firma.com", EmailFinder.Pick(html, "www.firma.com"));

    [Fact]
    public void Baglanti_satiri_dugme_olur_metindeki_adres_tiklanir()
    {
        const string metin = "Merhaba,\r\nAyrıntı https://a.com/x?a=1&b=2.\r\nMenüyü gör: https://b.com/m\r\n- Madde\r\n\r\nWhatsApp'tan yazın: {WhatsApp}\r\n\r\nSaat: 10:30 <b";
        var dolu = MailDesign.FillWhatsApp(metin, "https://wa.me/905320000000");
        foreach (var h in new[] { MailDesign.Plain(dolu), MailDesign.Render(ProductMailTemplates.All()[0], "B", dolu, "G", "https://s.co") })
        {
            Assert.Contains("href=\"https://a.com/x?a=1&amp;b=2\"", h);
            Assert.Matches("href=\"https://b.com/m\"[^>]*display:inline-block[^>]*>Men&#252;y&#252; g&#246;r</a>", h);
            Assert.Contains("href=\"https://wa.me/905320000000\"", h);
            Assert.Contains("Saat: 10:30 &lt;b", h);
        }
        var bos = MailDesign.FillWhatsApp(metin, null);
        Assert.DoesNotContain("WhatsApp", bos);
        Assert.Contains("- Madde", bos);
        Assert.Contains("Saat", bos);
        Assert.Equal("<p>https://x.co</p>", MailDesign.Plain("<p>https://x.co</p>"));
    }

    [Theory]
    [InlineData("<a href='mailto:kuantumgüvenlik.tr@gmail.com'>", null)] // yarım adres alınmaz
    [InlineData("{\"t\":\"Adres\\ninfo@firma.com\"}", "info@firma.com")]
    [InlineData("<a href='mailto:%20info@firma.com'>", "info@firma.com")]
    [InlineData("kvkk@firma.com ali@firma.com", "ali@firma.com")]
    public void Yanlis_adres_alinmaz(string html, string? beklenen) => Assert.Equal(beklenen, EmailFinder.Pick(html, "firma.com"));

    [Fact]
    public async Task Eposta_kvkk_sayfasinda_ve_sertifikasi_bozuk_sitede_de_bulunur()
    {
        await using var o = new Ortam();
        o.Siteler.Yanit = (adres, _) => adres.StartsWith("https:") ? throw new HttpRequestException("sertifika")
            : adres.EndsWith("/kvkk-metni") ? (HttpStatusCode.OK, "Başvuru: info@firma.com") : (HttpStatusCode.OK, "<a href='/kvkk-metni'>KVKK</a>");
        Assert.Equal("info@firma.com", await o.Services.GetRequiredService<EmailFinder>().FindAsync("https://www.firma.com", default));
    }

    [Fact]
    public async Task Whatsapp_sirasi_yazilani_istemeyeni_ve_sabit_hatti_gostermez()
    {
        await using var o = new Ortam();
        var (t, id, _) = await o.MusteriAsync();
        async Task<string> Sira(string yol) => (await t.Oku(yol)).Split("id=\"waGecmis\"")[0]; // geçmişteki "Cevap verdi" bağlantıları hariç
        var (baska, baskaId, _) = await o.MusteriAsync();
        var a = o.Firma(id, "Ali'nin Kafesi", "0532 111 22 33", null);
        o.Firma(id, "Ayni Numara", "+90 532 111 22 33", null);
        o.Firma(id, "Sabit Hat", "0216 111 22 33", null);
        var c = o.Firma(id, "Can Lokanta", "0533 111 22 33", null);
        o.Firma(id, "Epostali Firma", "0535 111 22 33");
        o.Firma(baskaId, "Yabanci Firma", "0534 111 22 33", null);

        var sayfa = WebUtility.HtmlDecode(await t.Oku("/whatsapp"));
        Assert.Contains("Can Lokanta", sayfa);
        Assert.Contains("https://wa.me/905331112233", sayfa);
        Assert.DoesNotContain("Sabit Hat", sayfa);
        Assert.DoesNotContain("Epostali Firma", sayfa); // e-postası olana mail gider
        Assert.Contains("Epostali Firma", await t.Oku("/whatsapp?kim=hepsi"));
        Assert.DoesNotContain("Yabanci Firma", sayfa);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sayfa, "href=\"https://wa.me/905321112233")); // aynı numara bir kez

        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "gonderildi"));
        Assert.Equal(("WhatsApp Yazıldı", "Sent"), o.Db(d => d.Leads.Where(x => x.Id == a).AsEnumerable().Select(x => (x.Status, x.WhatsAppResult!)).Single()));
        Assert.DoesNotContain("href=\"https://wa.me/905321112233", await Sira("/whatsapp"));
        Assert.Contains("href=\"https://wa.me/905321112233", await Sira($"/whatsapp?firma={a}")); // firma sayfasından yine açılır

        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "geri"));
        Assert.Contains("href=\"https://wa.me/905321112233", await Sira("/whatsapp"));
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{c}"), ("sonuc", "istemiyor"));
        Assert.DoesNotContain("href=\"https://wa.me/905331112233", await Sira($"/whatsapp?firma={c}"));
        Assert.NotNull(o.Db(d => d.Leads.Single(x => x.Id == c).UnsubscribedAt));

        // Yöneticide üç ayrı durum mesajı var; müşteride QR menü metni yok. "Geç" sıradan düşürür, durumu değiştirmez
        var y = await o.YoneticiAsync();
        var yonetici = WebUtility.HtmlDecode(await y.Oku("/whatsapp"));
        foreach (var durum in new[] { "siteyok", "urunyok", "ikisiyok" }) Assert.Contains($"\"kod\":\"{durum}\"", yonetici);
        Assert.DoesNotContain("urunyok", await t.Oku("/whatsapp"));
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "gec"));
        Assert.Equal(("Yeni", "Skip"), o.Db(d => d.Leads.Where(x => x.Id == a).AsEnumerable().Select(x => (x.Status, x.WhatsAppResult!)).Single()));
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "geri"));

        // Cevap veren görüşüldüye geçer; yöneticinin her mesajında inceleme bağlantısı var
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "gonderildi"));
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "cevap"));
        Assert.Equal("Görüşüldü", o.Db(d => d.Leads.Single(x => x.Id == a).Status));
        foreach (var d in FirmaRadar.Helpers.WhatsAppMesajlari.Konular(true).SelectMany(x => x.Durumlar)) Assert.Contains("https://", d.Metin);
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "geri"));

        // Başkasının firması işaretlenemez
        Assert.Equal(HttpStatusCode.NotFound, (await baska.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "gonderildi"))).StatusCode);
        Assert.Null(o.Db(d => d.Leads.Single(x => x.Id == a).WhatsAppAt));
    }

    [Fact]
    public async Task Tek_mail_yalniz_secilen_firmaya_duz_yazi_gider()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, id, _) = await o.MusteriAsync();
        var yabanci = o.Firma(id, "Müşterinin Firması", eposta: "baskasi@ornek.com");
        int Ekle(string ad, string? eposta) => o.Db(d => { var l = new Lead { CompanyName = ad, Email = eposta }; d.Leads.Add(l); d.SaveChanges(); return l.Id; });
        var a = Ekle("Ali Kafe", "ali@ornek.com");
        Ekle("Ali Kafe Şube", "ALI@ornek.com");
        var c = Ekle("Can Kafe", "can@ornek.com");
        Ekle("Postasız Kafe", null);
        async Task<string> Sira() => WebUtility.HtmlDecode(await y.Oku("/tek-mail")).Split("id=\"tmGecmis\"")[0];
        async Task<string> Yolla(int firma, string cevap = "false", string konu = "{FirmaAdi} için QR menü") =>
            await (await y.GonderSayfadan("/tek-mail", "/tek-mail/gonder", ("id", $"{firma}"), ("subject", konu), ("body", "Merhaba {FirmaAdi}"), ("cevap", cevap))).Content.ReadAsStringAsync();

        Assert.Contains("Mail ayarları eksik", System.Text.RegularExpressions.Regex.Unescape(await Yolla(a)));
        await y.Gonder("/ayarlar/mail", ("SmtpHost", "mail.test.co"), ("SmtpPort", "465"), ("MailAddress", "ben@test.co"), ("MailPassword", "gizli-1"), ("SenderName", "Çevik"));
        var sayfa = await Sira();
        Assert.Contains("Can Kafe", sayfa);
        Assert.DoesNotContain("Postasız Kafe", sayfa);
        Assert.DoesNotContain("Müşterinin Firması", sayfa);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sayfa, "data-mail=\"(ali|ALI)@ornek.com\"")); // aynı adres bir kez

        // Gitmeyen mail firmayı yazıldı saymaz
        o.MailHatasi = "550 reddedildi";
        Assert.Contains("550 reddedildi", await Yolla(a));
        Assert.Equal("Yeni", o.Db(d => d.Leads.Single(x => x.Id == a).Status));
        o.MailHatasi = null;

        Assert.Equal("{\"hata\":null}", await Yolla(a));
        var m = Assert.Single(o.Mailler);
        Assert.Equal(("ali@ornek.com", "Ali Kafe için QR menü"), (m.To.Mailboxes.Single().Address, m.Subject));
        Assert.Null(m.HtmlBody);
        Assert.False(m.Headers.Contains("List-Unsubscribe"));
        Assert.Matches("(?s)^Merhaba Ali Kafe.*Çevik.*çıkar", m.TextBody);
        Assert.Equal("Mail Atıldı", o.Db(d => d.Leads.Single(x => x.Id == a).Status));
        Assert.DoesNotContain("Ali Kafe", await Sira()); // aynı adresli şube de düşer
        Assert.Contains("az önce", System.Text.RegularExpressions.Regex.Unescape(await Yolla(a))); // çift tıklama
        Assert.Single(o.Mailler);

        // Geri dönen maile rağmen yeniden yazılabilsin
        Assert.Contains("ali@ornek.com", (await y.Oku($"/tek-mail?firma={a}")).Split("id=\"tmGecmis\"")[0]);

        // Cevap verene ikinci mail
        o.Db(d => { foreach (var x in d.EmailLogs) x.SentAt = x.SentAt.AddHours(-1); return d.SaveChanges(); });
        Assert.Equal("{\"hata\":null}", await Yolla(a, "true"));
        Assert.Equal("Görüşüldü", o.Db(d => d.Leads.Single(x => x.Id == a).Status));

        await y.GonderSayfadan("/tek-mail", "/tek-mail/sonuc", ("id", $"{c}"), ("sonuc", "gec"));
        Assert.DoesNotContain("Can Kafe", await Sira());
        await y.GonderSayfadan("/tek-mail", "/tek-mail/sonuc", ("id", $"{c}"), ("sonuc", "geri"));
        Assert.Contains("Can Kafe", await Sira());
        await y.GonderSayfadan("/tek-mail", "/tek-mail/sonuc", ("id", $"{c}"), ("sonuc", "istemiyor"));
        Assert.DoesNotContain("Can Kafe", await Sira());
        Assert.Contains("almak istemiyor", System.Text.RegularExpressions.Regex.Unescape(await Yolla(c)));

        // Tasarım şablonu tek firmaya da gider; başka hesabın şablonu kullanılamaz
        var e = Ekle("Ece Kafe", "ece@ornek.com");
        var sablon = o.Db(d => d.MailTemplates.Single(x => x.TemplateName == "QR Menü Tanıtımı" && x.TenantId == null).Id);
        var gizli = o.Db(d => { var s = new MailTemplate { TenantId = id, TemplateName = "Müşterinin Tasarımı", Subject = "a", Body = "b", Heading = "c", IsDesigned = true }; d.MailTemplates.Add(s); d.SaveChanges(); return s.Id; });
        Assert.Contains("QR Menü Tanıtımı", await Sira());
        Assert.DoesNotContain("Müşterinin Tasarımı", await Sira());
        async Task<string> Tasarimli(int no) => await (await y.GonderSayfadan("/tek-mail", "/tek-mail/gonder", ("id", $"{e}"), ("subject", "{FirmaAdi} için"), ("body", "Merhaba {FirmaAdi}"), ("templateId", $"{no}"))).Content.ReadAsStringAsync();
        Assert.Contains("Şablon bulunamadı", System.Text.RegularExpressions.Regex.Unescape(await Tasarimli(gizli)));
        Assert.Equal("{\"hata\":null}", await Tasarimli(sablon));
        Assert.Equal("ece@ornek.com", o.Mailler[^1].To.Mailboxes.Single().Address);
        Assert.Contains("/mail/qrmenu.png", o.Mailler[^1].HtmlBody);
        Assert.Contains("Merhaba Ece Kafe", o.Mailler[^1].HtmlBody);
        // Tek kişilik mail toplu diye işaretlenmez; çıkış yolu yine yazar (kampanyadaki başlık öbür testte)
        Assert.False(o.Mailler[^1].Headers.Contains("List-Unsubscribe") || o.Mailler[^1].Headers.Contains("List-Unsubscribe-Post"));
        Assert.DoesNotContain("ileti-iptal", o.Mailler[^1].HtmlBody + o.Mailler[^1].TextBody);
        Assert.Contains("çıkar", WebUtility.HtmlDecode(o.Mailler[^1].HtmlBody));
        Assert.Contains("çıkar", o.Mailler[^1].TextBody);
        o.Mailler.RemoveAt(o.Mailler.Count - 1);

        // Başkasının firmasına yazılamaz
        Assert.Equal(HttpStatusCode.NotFound, (await y.GonderSayfadan("/tek-mail", "/tek-mail/gonder", ("id", $"{yabanci}"), ("subject", "a"), ("body", "b"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await t.GonderSayfadan("/tek-mail", "/tek-mail/sonuc", ("id", $"{a}"), ("sonuc", "gec"))).StatusCode);
        Assert.Equal(2, o.Mailler.Count);
    }

    [Fact]
    public void Geri_donen_mailin_nedeni_okunur()
    {
        static BounceReader.Bounce Oku(string ham) => BounceReader.Parse(MimeKit.MimeMessage.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(ham.ReplaceLineEndings("\r\n")))));
        var x = Oku("From: MAILER-DAEMON@test.co\nContent-Type: multipart/report; report-type=delivery-status; boundary=b\n\n--b\nContent-Type: text/plain\n\nOlmadi\n--b\nContent-Type: message/delivery-status\n\nReporting-MTA: dns; test.co\n\nFinal-Recipient: rfc822; ali@gmail.com\nStatus: 5.7.26\nDiagnostic-Code: smtp; 550 5.7.26 Unauthenticated\n\n--b--\n");
        Assert.Equal(("ali@gmail.com", "550 5.7.26 Unauthenticated"), (x.Recipient, x.Reason));
        x = Oku("From: postmaster@test.co\nContent-Type: text/plain\n\nMail gitmedi: veli@firma.com\nRemote said: 554 Message rejected as spam\nBitti");
        Assert.Equal(("veli@firma.com", "Remote said: 554 Message rejected as spam"), (x.Recipient, x.Reason));
    }

    [Fact]
    public async Task Yonetici_kendi_mailinden_yalniz_kendi_firmalarina_gonderir()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (_, id, _) = await o.MusteriAsync();
        o.Firma(id, "Müşterinin Firması", eposta: "baskasinin@ornek.com");
        o.Db(d => { d.Leads.Add(new Lead { CompanyName = "Benim Firmam", Email = "benim@ornek.com" }); return d.SaveChanges(); });

        await y.Gonder("/ayarlar/mail", ("SmtpHost", "mail.test.co"), ("SmtpPort", "465"), ("MailAddress", "tanitim@test.co"), ("MailPassword", "gizli-1"), ("SenderName", "Tanıtım"), ("dene", "1"), ("to", "ben@gmail.com"));
        Assert.Equal(("ben@gmail.com", "tanitim@test.co"), (o.Mailler.Single().To.Mailboxes.Single().Address, o.Mailler.Single().From.Mailboxes.Single().Address));
        var ilk = o.Db(d => d.MailTemplates.First(x => x.TemplateName == "QR Menü Tanıtımı").Id);
        await y.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/deneme", ("id", $"{ilk}"), ("to", "bozuk adres"));
        Assert.Single(o.Mailler);
        await y.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/deneme", ("id", $"{ilk}"), ("to", "ben@gmail.com"));
        Assert.Equal("ben@gmail.com", o.Mailler[1].To.Mailboxes.Single().Address);
        var liste = await y.Oku("/mail-sablonlari");
        Assert.Contains("ben@gmail.com", liste);
        Assert.Contains("sira-no-1", liste); // sunucunun yanıtı görünür
        o.Mailler.RemoveAt(1);

        // İletim testi: düz yazıdan tam tasarıma 4 mail; görsel yalnızca sonuncuda
        await y.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/iletim-testi", ("to", "ben@gmail.com"));
        Assert.Equal([false, false, false, true], o.Mailler.Skip(1).Select(x => x.HtmlBody?.Contains("<img") ?? false));
        Assert.Contains("4. tam tasarım: sunucu kabul etti", WebUtility.HtmlDecode(await y.Oku("/mail-sablonlari")));
        o.MailHatasi = "550 reddedildi";
        await y.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/iletim-testi", ("to", "ben@gmail.com"));
        Assert.Contains("GÖNDERİLEMEDİ. 550 reddedildi", WebUtility.HtmlDecode(await y.Oku("/mail-sablonlari")));
        o.MailHatasi = null;
        o.Mailler.RemoveRange(1, 4);
        // Şifre sayfaya yazılmaz, veritabanında açık durmaz; boş bırakınca silinmez
        await y.Gonder("/ayarlar/mail", ("SmtpHost", "mail.test.co"), ("SmtpPort", "465"), ("MailAddress", "tanitim@test.co"), ("MailPassword", ""), ("SenderName", "Tanıtım"));
        Assert.DoesNotContain("gizli-1", await y.Oku("/ayarlar/mail"));
        Assert.DoesNotContain("gizli-1", o.Db(d => d.SystemSettings.Single(x => x.Key == "SmtpSifre").Value));

        var sayfa = WebUtility.HtmlDecode(await y.Oku("/mail"));
        Assert.Contains("Benim Firmam", sayfa);
        Assert.DoesNotContain("Müşterinin Firması", sayfa);
        var sablon = o.Db(d => d.MailTemplates.Single(x => x.TemplateName == "QR Menü Tanıtımı" && x.TenantId == null));
        await y.GonderSayfadan("/mail", "/gonderimler/baslat", ("type", "Mail"), ("targetGroup", "all"), ("templateId", $"{sablon.Id}"), ("subject", sablon.Subject), ("message", sablon.Body), ("consent", "true"));
        for (var i = 0; i < 100 && o.Mailler.Count < 2; i++) await Task.Delay(100);
        await Task.Delay(500);
        var m = Assert.Single(o.Mailler.Skip(1));
        Assert.Equal("benim@ornek.com", m.To.Mailboxes.Single().Address);
        Assert.Equal(("Tanıtım", "tanitim@test.co"), (m.From.Mailboxes.Single().Name, m.From.Mailboxes.Single().Address));
        Assert.Contains("/mail/qrmenu.png", m.HtmlBody);
        Assert.EndsWith("@test.co", m.MessageId);
        using (var ham = new MemoryStream()) { m.WriteTo(ham); Assert.All(ham.ToArray(), b => Assert.True(b < 128)); }
        // Mail programının tek tıkla çıkışı: çerezsiz ve formsuz
        var cikis = new Uri(m.Headers["List-Unsubscribe"].Trim('<', '>'));
        using (var c = o.CreateClient()) Assert.Equal(HttpStatusCode.OK, (await c.PostAsync(cikis.PathAndQuery, new FormUrlEncodedContent([new("List-Unsubscribe", "One-Click")]))).StatusCode);
        Assert.NotNull(o.Db(d => d.Leads.Single(x => x.CompanyName == "Benim Firmam").UnsubscribedAt));
        o.Db(d => { d.Leads.Single(x => x.CompanyName == "Benim Firmam").UnsubscribedAt = null; return d.SaveChanges(); });

        o.MailHatasi = "Kutu dolu"; // neden listede kalır
        await y.GonderSayfadan("/mail", "/mail/gonder", ("leadId", $"{o.Db(d => d.Leads.Single(x => x.CompanyName == "Benim Firmam").Id)}"), ("subject", "k"), ("body", "b"));
        await y.Oku("/mail");
        Assert.Contains("Kutu dolu", await y.Oku("/mail"));
    }
}
