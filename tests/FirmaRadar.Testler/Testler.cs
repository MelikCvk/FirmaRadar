using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FirmaRadar.Testler;

public class Testler(Ortam o) : IClassFixture<Ortam>
{
    [Fact]
    public async Task Kisa_adresler_calisir_eskiler_yonlenir_giris_istenen_sayfaya_doner()
    {
        await o.YoneticiAsync();
        foreach (var (eski, yeni) in new[] { ("/SuperAdmin", "/yonetim"), ("/Account/Login", "/giris"), ("/Leads/Details/5", "/firmalar/detay/5"), ("/admin", "/yonetim") })
            Assert.Equal(yeni, (await o.Ac().Al(eski)).Headers.Location?.OriginalString);

        Assert.Equal("/giris?donus=/yonetim", (await o.Ac().Al("/yonetim")).Headers.Location?.OriginalString);
        foreach (var (donus, hedef) in new[] { ("/yonetim/ayarlar", "/yonetim/ayarlar"), ("https://kotu.example", "/yonetim"), ("//kotu.example", "/yonetim") })
            Assert.Equal(hedef, (await o.Ac().Gonder("/giris?donus=" + donus, ("email", Ortam.YoneticiEposta), ("password", Ortam.Sifre))).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Bos_veritabaninda_baslangic_verisi_kurulur()
    {
        await o.YoneticiAsync();
        Assert.Equal("tamam", await o.Ac().Oku("/saglik"));
        Assert.Equal(4, o.Db(d => d.SubscriptionPlans.Count(x => x.SearchLimit > 0)));
        Assert.Equal(SectorOptions.All.Sum(x => x.Names.Length), o.Db(d => d.SectorOptions.Count()));
        Assert.Equal(6, o.Db(d => d.MailTemplates.Count(x => x.IsSystemTemplate)));
        Assert.False(File.Exists(Path.Combine(o.Klasor, "kurulum-kodu.txt")));
        // Kurulum ikinci kez yapılamaz
        Assert.Equal("/giris", (await o.Ac().Al("/kurulum")).Headers.Location?.OriginalString);
        // Eski sürümün varsayılan hesabı yok
        Assert.Contains("hatalı", WebUtility.HtmlDecode(await (await o.Ac().Gonder("/giris", ("email", "admin@firmaradar.com"), ("password", "Admin123!"))).Content.ReadAsStringAsync()));
    }

    [Theory]
    [InlineData("/panel")]
    [InlineData("/gonderimler")]
    [InlineData("/sms-sablonlari")]
    [InlineData("/firmalar")]
    [InlineData("/firmalar/ekle")]
    [InlineData("/firma-ara")]
    [InlineData("/mail")]
    [InlineData("/sms")]
    [InlineData("/whatsapp")]
    [InlineData("/mail-sablonlari")]
    [InlineData("/mail-sablonlari/ekle")]
    [InlineData("/ayarlar")]
    [InlineData("/sifre-degistir")]
    public async Task Sayfalar_acilir_girissiz_kapalidir(string yol)
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Firma(id);
        await t.Oku(yol);
        await (await o.YoneticiAsync()).Oku(yol);
        Assert.Equal(yol == "/panel" ? "/giris" : "/giris?donus=" + yol, (await o.Ac().Al(yol)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Musteriye_ozel_ve_yoneticiye_ozel_sayfalar()
    {
        var (t, _, _) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        await t.Oku("/ayarlar/mail");
        await t.Oku("/ayarlar/sms");
        await y.Oku("/yonetim");
        await y.Oku("/yonetim/sektorler");
        await y.Oku("/yonetim/sektorler/ekle");
        Assert.DoesNotContain("href=\"/yonetim\"", await t.Oku("/panel"));
        await o.Ac().Oku("/gizlilik");

        // Müşteri ortak sektör listesine ve yönetime dokunamaz
        var adet = o.Db(d => d.SectorOptions.Count());
        var sektor = o.Db(d => d.SectorOptions.First().Id);
        await t.GonderSayfadan("/firmalar/ekle", "/yonetim/sektorler/sil", ("id", $"{sektor}"));
        await t.GonderSayfadan("/firmalar/ekle", "/yonetim/sektorler/ekle", ("Name", "Sızma"), ("IsActive", "true"));
        Assert.Equal(adet, o.Db(d => d.SectorOptions.Count()));
        foreach (var yol in new[] { "/yonetim/sektorler", "/yonetim" })
            Assert.Equal("/panel", (await t.Al(yol)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Hatali_adres_ve_hata_sayfasi_cokmez()
    {
        var y = await o.Ac().Al("/olmayan-sayfa");
        Assert.Equal(HttpStatusCode.NotFound, y.StatusCode);
        Assert.Contains("Sayfa bulunamadı", WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync()));
        Assert.Contains("Bir sorun oluştu", await o.Ac().Oku("/Home/Error"));
    }

    [Fact]
    public async Task Form_guvenlik_kodu_olmadan_gonderilemez()
    {
        var (t, id, _) = await o.MusteriAsync();
        var y = await t.GonderHam("/ayarlar/mail", ("SmtpHost", "kotu.example"), ("SmtpPort", "587"));
        Assert.Equal(HttpStatusCode.BadRequest, y.StatusCode);
        Assert.False(o.Db(d => d.TenantMailSettings.Any(x => x.TenantId == id)));
    }

    [Fact]
    public async Task Sifre_denemesi_sinirlanir()
    {
        var (_, _, eposta) = await o.MusteriAsync();
        for (var i = 0; i < 5; i++) await o.Ac().Gonder("/giris", ("email", eposta), ("password", "yanlis"));
        var y = await o.Ac().Gonder("/giris", ("email", eposta), ("password", Ortam.Sifre));
        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        Assert.Contains("Çok fazla hatalı deneme", WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync()));
        // Aynı adresten başkaları etkilenmesin diye temizle
        o.Services.GetRequiredService<AttemptLimiter>().Reset("giris-ip:-");
    }

    [Fact]
    public async Task Kapatilan_musteri_aninda_cikar_suresi_dolan_yalnizca_bilgi_gorur()
    {
        var (t, id, eposta) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        var bitis = o.Db(d => d.TenantSubscriptions.Single(x => x.TenantId == id).EndsAt)!.Value;
        Assert.InRange((bitis - DateTime.Now).TotalDays, 13.9, 14.1);

        await y.GonderSayfadan("/yonetim", "/yonetim/musteri", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", "2020-01-01"), ("isActive", "true"));
        Assert.Equal("/sure-doldu", (await t.Al("/firmalar")).Headers.Location?.OriginalString);
        Assert.Contains("süreniz doldu", await t.Oku("/sure-doldu"));

        await y.GonderSayfadan("/yonetim", "/yonetim/musteri", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", ""), ("isActive", "true"));
        Assert.Contains("Pro", await t.Oku("/panel"));

        await y.GonderSayfadan("/yonetim", "/yonetim/musteri", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", ""), ("isActive", "false"));
        Assert.Equal("/giris?donus=/firmalar", (await t.Al("/firmalar")).Headers.Location?.OriginalString);
        Assert.Contains("kapalı", WebUtility.HtmlDecode(await (await o.Ac().Gonder("/giris", ("email", eposta), ("password", Ortam.Sifre))).Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Paket_duzenlenir_ve_gecici_sifre_calisir()
    {
        var (t, id, eposta) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        var plan = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Enterprise").Id);
        await y.GonderSayfadan("/yonetim", "/yonetim/paket", ("id", $"{plan}"), ("leadLimit", "0"), ("searchLimit", "2500"), ("mailLimit", "0"), ("smsLimit", "0"), ("monthlyPrice", "4999,50"));
        Assert.Equal(4999.50m, o.Db(d => d.SubscriptionPlans.Single(x => x.Id == plan).MonthlyPrice));

        var kullanici = o.Db(d => d.AppUsers.Single(x => x.TenantId == id).Id);
        await y.GonderSayfadan("/yonetim", "/yonetim/sifre-sifirla", ("userId", $"{kullanici}"));
        var gecici = Regex.Match(await y.Oku("/yonetim"), "geçici şifre: ([a-z0-9]{12})").Groups[1].Value;
        Assert.Equal("/giris", (await t.Al("/panel")).Headers.Location?.OriginalString); // eski oturum kapandı
        var yeni = await o.GirisAsync(eposta, gecici);
        await yeni.Gonder("/sifre-degistir", ("currentPassword", gecici), ("newPassword", "Yeni-Sifre-22"));
        Assert.Contains("Şifreniz değiştirildi", await yeni.Oku("/sifre-degistir"));
        await o.GirisAsync(eposta, "Yeni-Sifre-22");
    }

    [Fact]
    public async Task Musteri_baskasinin_firmasini_goremez_degistiremez()
    {
        var (_, a, _) = await o.MusteriAsync();
        var (b, _, _) = await o.MusteriAsync();
        var id = o.Firma(a, "Gizli Firma");
        Assert.Equal("/firmalar", (await b.Al($"/firmalar/detay/{id}")).Headers.Location?.OriginalString);
        Assert.DoesNotContain("Gizli Firma", await b.Oku("/firmalar"));
        foreach (var eylem in new[] { "Delete", "Unsubscribe" })
            await b.GonderSayfadan("/firmalar/ekle", $"/firmalar/{eylem}", ("id", $"{id}"));
        await b.GonderSayfadan("/firmalar/ekle", "/firmalar/duzenle", ("Id", $"{id}"), ("CompanyName", "Ele geçti"), ("Status", "Yeni"));
        await b.GonderSayfadan("/firmalar/ekle", "/mail/gonder", ("leadId", $"{id}"), ("subject", "x"), ("body", "y"));
        var l = o.Db(d => d.Leads.Single(x => x.Id == id));
        Assert.Equal(("Gizli Firma", (DateTime?)null), (l.CompanyName, l.UnsubscribedAt));
        Assert.Empty(o.Mailler.Where(m => m.Subject == "x"));
    }

    [Fact]
    public async Task Firma_eklenir_duzenlenir_silinir_sayfalanir()
    {
        var (t, id, _) = await o.MusteriAsync();
        await t.Gonder("/firmalar/ekle", ("CompanyName", "Çınar İnşaat"), ("Phone", "0532 000 00 00"), ("Website", "javascript:alert(1)"), ("Status", "Yeni"));
        var l = o.Db(d => d.Leads.Single(x => x.TenantId == id));
        Assert.DoesNotContain("href=\"javascript", await t.Oku($"/firmalar/detay/{l.Id}"));
        await t.GonderSayfadan($"/firmalar/duzenle/{l.Id}", "/firmalar/duzenle", ("Id", $"{l.Id}"), ("CompanyName", "Çınar Yapı"), ("Status", "Aranacak"));
        Assert.Contains("Çınar Yapı", await t.Oku("/firmalar?search=Yapı"));
        await t.GonderSayfadan("/firmalar/ekle", "/firmalar/sil", ("id", $"{l.Id}"));
        Assert.False(o.Db(d => d.Leads.Any(x => x.TenantId == id)));

        o.Db(d => { d.Leads.AddRange(Enumerable.Range(0, 150).Select(i => new Lead { TenantId = id, CompanyName = $"Toplu-{i:000}", CreatedAt = DateTime.Now.AddMinutes(-i) })); return d.SaveChanges(); });
        var ilk = await t.Oku("/firmalar");
        Assert.Contains("page=2", ilk);
        Assert.Contains("Toplu-000", ilk);
        Assert.DoesNotContain("Toplu-030", ilk);
        Assert.Contains("Toplu-030", await t.Oku("/firmalar?page=2"));
        Assert.Contains("Toplu-149", await t.Oku("/firmalar?sort=ad-ters"));
        Assert.DoesNotContain("Toplu-149", await t.Oku("/firmalar?sort=ad"));
    }

    [Fact]
    public async Task Firmalar_iletisim_ve_siteye_gore_suzulur()
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Firma(id, "Fcepli", "+90 (532) 000 00 01", null);
        o.Firma(id, "Fsabitli", "0216 505 00 02", "a@ornek.com");
        o.Firma(id, "Fpostali", "", "b@ornek.com");
        o.Firma(id, "Fbos", null, "");
        o.Sql($"UPDATE Leads SET Website = 'https://ornek.com' WHERE TenantId = {id} AND CompanyName = 'Fbos'");
        foreach (var (sorgu, beklenen) in new[] { ("iletisim=eposta", "Fpostali Fsabitli"), ("iletisim=telefon", "Fcepli Fsabitli"), ("iletisim=cep", "Fcepli"), ("iletisim=eposta-ve-telefon", "Fsabitli"),
            ("iletisim=eposta-veya-telefon", "Fcepli Fpostali Fsabitli"), ("site=var", "Fbos"), ("site=yok&iletisim=eposta", "Fpostali Fsabitli"), ("iletisim=bilinmeyen", "Fbos Fcepli Fpostali Fsabitli") })
            foreach (var yol in new[] { "/firmalar?", "/firmalar/excel?" })
                Assert.Equal((yol + sorgu, beklenen), (yol + sorgu, string.Join(" ", Regex.Matches(await t.Oku(yol + sorgu), "F(cepli|sabitli|postali|bos)").Select(x => x.Value).Distinct().Order())));
    }

    [Fact]
    public async Task Deneme_hesabi_kisa_arama_yapar_mail_ve_sms_kilitlidir()
    {
        o.Ag.Yanit = Google;
        var (t, id, _) = await o.MusteriAsync(SubscriptionPlan.Trial);
        var paket = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == SubscriptionPlan.Trial));
        Assert.Equal((20, 0, 0), (paket.LeadLimit, paket.MailLimit, paket.SmsLimit));

        o.Ag.Istekler.Clear();
        await t.Gonder("/firma-ara", ("country", "Türkiye"), ("countryPlaceId", "TR"), ("city", "Bursa"), ("selectedSectors", "Kafe"));
        Assert.Contains("\"pageSize\":10", o.Ag.Istekler.Single(x => x.Adres.Contains("places")).Govde);

        o.Firma(id);
        foreach (var yol in new[] { "/mail", "/sms", "/whatsapp" })
        {
            var sayfa = await t.Oku(yol);
            Assert.Contains("Paketleri gör", sayfa);
            Assert.DoesNotContain("name=\"leadId\"", sayfa);
        }
        await t.GonderSayfadan("/firmalar/ekle", "/gonderimler/baslat", ("type", "Mail"), ("targetGroup", "all"), ("subject", "a"), ("message", "b"), ("consent", "true"));
        Assert.False(o.Db(d => d.BulkJobs.Any(x => x.TenantId == id)));
        Assert.DoesNotContain("<h2>Deneme</h2>", await t.Oku("/paketim"));
    }

    [Fact]
    public async Task Yonetici_musteri_ve_kullaniciyi_duzenler_kapatir()
    {
        var (t, id, eposta) = await o.MusteriAsync();
        var (_, _, baska) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        var kisi = o.Db(d => d.AppUsers.Single(x => x.Email == eposta).Id);
        AppUser Kisi() => o.Db(d => d.AppUsers.Single(x => x.Id == kisi));

        var yeni = $"{Guid.NewGuid():N}@test.co";
        await y.GonderSayfadan("/yonetim", "/yonetim/kullanici", ("userId", $"{kisi}"), ("fullName", "Yeni Ad"), ("email", yeni), ("isActive", "true"));
        Assert.Equal(("Yeni Ad", yeni), (Kisi().FullName, Kisi().Email));

        // Başkasının e-postası verilemez; yöneticinin kendisi bu formdan değiştirilemez
        await y.GonderSayfadan("/yonetim", "/yonetim/kullanici", ("userId", $"{kisi}"), ("fullName", "Yeni Ad"), ("email", baska), ("isActive", "true"));
        Assert.Equal(yeni, Kisi().Email);
        var yonetici = o.Db(d => d.AppUsers.First(x => x.Role == "SuperAdmin").Id);
        await y.GonderSayfadan("/yonetim", "/yonetim/kullanici", ("userId", $"{yonetici}"), ("fullName", "X"), ("email", "x@test.co"), ("isActive", "false"));
        Assert.True(o.Db(d => d.AppUsers.Single(x => x.Id == yonetici).IsActive));

        // Müşteri bu adresleri kullanamaz
        await t.GonderSayfadan("/firmalar/ekle", $"/yonetim/musteri-durum/{id}");
        Assert.True(o.Db(d => d.Tenants.Single(x => x.Id == id).IsActive));

        await y.GonderSayfadan("/yonetim", $"/yonetim/musteri-durum/{id}");
        Assert.False(o.Db(d => d.Tenants.Single(x => x.Id == id).IsActive));
        Assert.Equal(HttpStatusCode.Redirect, (await t.Al("/panel")).StatusCode);
        await y.GonderSayfadan("/yonetim", $"/yonetim/musteri-durum/{id}");
        Assert.True(o.Db(d => d.Tenants.Single(x => x.Id == id).IsActive));
    }

    // Her aramada 20 farklı firma; adres 250 karakterden uzun, puan küsuratlı
    private static (HttpStatusCode, string) Google(string adres, string govde)
    {
        var sorgu = JsonDocument.Parse(govde).RootElement.GetProperty("textQuery").GetString();
        if (sorgu!.StartsWith("Bozuk")) return (HttpStatusCode.Forbidden, "{\"error\":{\"message\":\"gizli ayrinti\"}}");
        return (HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            places = Enumerable.Range(0, 20).Select(i => new
            {
                id = $"{sorgu}-{i}", displayName = new { text = $"{sorgu} {i}" }, formattedAddress = "Adres", nationalPhoneNumber = $"0532 000 00 {i:00}",
                websiteUri = "https://ornek.com/?utm=" + new string('x', 400), googleMapsUri = "https://maps.google.com/?cid=1", rating = 4.5, userRatingCount = 10
            })
        }));
    }

    private static (string, string)[] Arama(params string[] sektorler) =>
        [("country", "Türkiye"), ("countryPlaceId", "TR"), ("city", "İstanbul"), .. sektorler.Select(s => ("selectedSectors", s))];

    [Fact]
    public async Task Arama_yapilir_240_sonucun_hepsi_kaydedilir_ve_haktan_duser()
    {
        o.Ag.Yanit = Google;
        var (t, id, _) = await o.MusteriAsync();
        var y = await t.Gonder("/firma-ara", Arama([.. Enumerable.Range(1, 12).Select(i => $"Sektör{i}")]));
        var html = await y.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, y.StatusCode);

        // Sayfanın kendi formunu, tarayıcının göndereceği gibi gönder
        var alanlar = Regex.Matches(html, "<input type=\"hidden\" name=\"(places\\[[^\"]+)\" value=\"([^\"]*)\"").Select(m => (m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value))).ToArray();
        Assert.Equal(240, alanlar.Count(x => x.Item1.EndsWith(".PlaceId")));
        y = await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("city", "İstanbul"), ("saveMode", "all")]);
        Assert.Contains("240 firma kaydedildi", WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync()));

        var l = o.Db(d => d.Leads.Where(x => x.TenantId == id).ToList());
        Assert.Equal(240, l.Count);
        Assert.All(l, x => Assert.Equal((4.5m, "https://ornek.com/", "İstanbul"), (x.Rating!.Value, x.Website!, x.City!)));
        Assert.Equal(12, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SearchCount));

        // İkinci kayıtta aynı firmalar atlanır
        await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "all")]);
        Assert.Equal(240, o.Db(d => d.Leads.Count(x => x.TenantId == id)));
    }

    /// <summary>firma-verisi.py'nin ürettiği dosyanın küçük bir örneği.</summary>
    private static void AcikVeriYaz(string klasor, string ad, params (string Id, string Ad, string Kategori, string Ilce, string Mahalle, string? Tel, string? Eposta)[] firmalar)
    {
        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(klasor, ad)};Pooling=False");
        c.Open();
        void Calistir(string sql, params object?[] p)
        {
            using var k = c.CreateCommand();
            k.CommandText = sql;
            for (var i = 0; i < p.Length; i++) k.Parameters.AddWithValue("$" + i, p[i] ?? DBNull.Value);
            k.ExecuteNonQuery();
        }
        Calistir("""
            CREATE TABLE Firma (IlceSade TEXT NOT NULL, Id TEXT NOT NULL, Ad TEXT NOT NULL, AdSade TEXT NOT NULL, Kategori TEXT NOT NULL, Ilce TEXT NOT NULL, Mahalle TEXT, MahalleSade TEXT, Adres TEXT,
              Telefon TEXT, Site TEXT, Eposta TEXT, Guven REAL NOT NULL, PRIMARY KEY (IlceSade, Id)) WITHOUT ROWID;
            CREATE TABLE Kategori (Ad TEXT PRIMARY KEY, Yol TEXT NOT NULL); CREATE TABLE Bilgi (Ad TEXT PRIMARY KEY, Deger TEXT);
            INSERT INTO Kategori VALUES ('orthodontics', ',health_care,dental_clinic,orthodontics,'), ('cafe', ',food_and_drink,cafe,'), ('gym', ',gym,');
            """);
        foreach (var (a, d) in new[] { ("Surum", "1"), ("Il", "İstanbul"), ("Sayi", firmalar.Length.ToString()) }) Calistir("INSERT INTO Bilgi VALUES ($0, $1)", a, d);
        foreach (var f in firmalar)
            Calistir("INSERT INTO Firma VALUES ($0,$1,$2,$3,$4,$5,$6,$7,'Sokak 1',$8,'https://site.ornek.com',$9,0.9)", AcikVeriSektor.Sade(f.Ilce), f.Id, f.Ad, $" {AcikVeriSektor.Sade(f.Ad)} ", f.Kategori, f.Ilce, f.Mahalle, AcikVeriSektor.Sade(f.Mahalle), f.Tel, f.Eposta);
    }

    [Fact]
    public async Task Sektor_sayfalari_aramayla_ayni_sayiyi_verir_firma_bilgisi_gostermez()
    {
        using var o = new Ortam();
        await o.YoneticiAsync();
        // Veri yokken sayfa ve bağlantı da yok
        Assert.Equal(HttpStatusCode.NotFound, (await o.Ac().Al("/firma-listesi")).StatusCode);
        Assert.DoesNotContain("/firma-listesi", await o.Ac().Oku("/"));
        Assert.DoesNotContain("/firma-listesi", await o.Ac().Oku("/sitemap.xml"));

        AcikVeriYaz(o.Klasor, "firma-verisi-1.db", [
            .. Enumerable.Range(0, 30).Select(i => ($"d{i}", $"Gizli Ad {i}", "orthodontics", i < 20 ? "Kadıköy" : "Şişli", "Moda", i < 15 ? "0216 111 22 33" : null, (string?)null)),
            ("d30", "Kelime Diş Kliniği", "gym", "Şişli", "Moda", null, null), ("k1", "Kahve", "cafe", "Şişli", "Moda", null, null)]);

        var veri = o.Services.GetRequiredService<AcikVeri>();
        var ozet = Assert.Single(veri.Ozetler()); // 20 firmadan az olan sektöre sayfa açılmaz
        Assert.Equal(("istanbul-dis-klinigi", 31, 15, 0), (ozet.Kod, ozet.Toplam, ozet.Telefon, ozet.Eposta));
        Assert.Equal([("Kadıköy", 20), ("Şişli", 11)], ozet.Ilceler);
        Assert.Equal(veri.Ara(veri.Bilgi!, [], [], ["Diş Kliniği"], false, null, null, 500, (_, _) => false).Toplam, ozet.Toplam);

        var sayfa = await o.Ac().Oku("/firma-listesi/istanbul-dis-klinigi");
        Assert.Contains("İstanbul diş kliniği listesi", sayfa);
        Assert.Contains("BreadcrumbList", sayfa);
        Assert.Contains("rel=\"canonical\" href=\"https://localhost/firma-listesi/istanbul-dis-klinigi\"", sayfa);
        Assert.DoesNotContain("Gizli Ad", sayfa);
        Assert.DoesNotContain("0216", sayfa);
        Assert.Contains("istanbul-dis-klinigi", await o.Ac().Oku("/firma-listesi"));
        Assert.Contains("/firma-listesi/istanbul-dis-klinigi", await o.Ac().Oku("/"));
        Assert.Contains("/firma-listesi/istanbul-dis-klinigi</loc>", await o.Ac().Oku("/sitemap.xml"));
        Assert.Equal(HttpStatusCode.NotFound, (await o.Ac().Al("/firma-listesi/istanbul-kafe")).StatusCode);
    }

    [Fact]
    public void Sektor_sayfalarinin_adlari_tabloda_vardir()
    {
        Assert.All(SektorSayfalari.Liste, x => Assert.True(AcikVeriSektor.Hepsi.ContainsKey(x.Sektor), x.Sektor));
        Assert.Equal(SektorSayfalari.Liste.Length, SektorSayfalari.Liste.Select(x => x.Adres).Distinct().Count());
        Assert.Equal(Konular.Liste.Length, Konular.Liste.Select(x => x.Adres).Distinct().Count());
    }

    [Fact]
    public async Task Ucretsiz_arama_googlea_gitmez_hak_dusurmez_ve_epostayla_kaydeder()
    {
        using var o = new Ortam();
        o.Ag.Yanit = Google;
        AcikVeriYaz(o.Klasor, "firma-verisi-1.db", ("eski", "Eski Diş", "orthodontics", "Kâğıthane", "Merkez", null, null));
        AcikVeriYaz(o.Klasor, "firma-verisi-2.db",
            ("1", "Beyaz Ortodonti", "orthodontics", "Kâğıthane", "Çağlayan", "0212 000 00 01", "bir@ornek.com"),
            ("2", "ŞİRİN DİŞ-HEKİMİ", "gym", "Kâğıthane", "Merkez", "0212 000 00 02", null),
            ("3", "Dişli Makine", "gym", "Kâğıthane", "Merkez", "0212 000 00 03", null),
            ("4", "Kadıköy Diş", "orthodontics", "Kadıköy", "Moda", "0216 000 00 04", "dort@ornek.com"),
            ("5", "Köşe Kahve", "cafe", "Kâğıthane", "Merkez", "0212 000 00 05", "bes@ornek.com"),
            ("6", "Zzz", "", "Şile", "Merkez", "0216 000 00 06", null));
        var (t, id, _) = await o.MusteriAsync();
        var hak = o.Db(d => d.TenantUsages.Where(x => x.TenantId == id).Sum(x => x.SearchCount));
        async Task<string> Ham(params (string, string)[] a) => await (await t.Gonder("/firma-ara", [("country", "Türkiye"), ("countryPlaceId", "TR"), .. a])).Content.ReadAsStringAsync();
        async Task<string[]> Ara(params (string, string)[] a) => Regex.Matches(await Ham(a), "\\.PlaceId\" value=\"([^\"]+)").Select(x => x.Groups[1].Value).ToArray();
        (string, string) dis = ("selectedSectors", "Diş Kliniği"), kagithane = ("selectedDistricts", "kağıthane");

        Assert.Contains("Henüz arama yapılmadı", await t.Oku("/firma-ara"));
        // En yeni dosya okunur; kategori alt dalı ve addaki tam kelime tutar, "Dişli" tutmaz
        Assert.Equal(["ov:1", "ov:2"], await Ara(dis, kagithane, ("city", "istanbul")));
        Assert.Equal(["ov:1", "ov:2", "ov:4"], (await Ara(dis)).Order());
        Assert.Equal(["ov:1"], await Ara(dis, kagithane, ("neighborhood", "ÇAĞLAYAN Mah.")));
        Assert.Equal(["ov:1"], await Ara(dis, kagithane, ("iletisim", "eposta")));
        Assert.Equal(["ov:1", "ov:2"], await Ara(dis, kagithane, ("iletisim", "telefon"), ("site", "var")));
        Assert.Contains("filtrelere uyan firma bulunamadı", WebUtility.HtmlDecode(await Ham(dis, kagithane, ("iletisim", "cep"))));
        Assert.Contains("filtrelere uyan firma bulunamadı", WebUtility.HtmlDecode(await Ham(dis, kagithane, ("site", "yok"))));
        Assert.Equal(["ov:5"], await Ara(("customSector", "köşe")));
        // Bütün sektörler seçilince hiçbir sektöre uymayan firma da gelir; seçilmeyince gelmez
        (string, string)[] hepsi = [.. SectorOptions.All.SelectMany(x => x.Names).Select(x => ("selectedSectors", x))];
        Assert.Equal(["ov:1", "ov:2", "ov:3", "ov:4", "ov:5", "ov:6"], (await Ara(hepsi)).Order());
        Assert.DoesNotContain("ov:6", await Ara(hepsi[1..]));
        Assert.Contains("bu ilçe bulunamadı: Çankaya", WebUtility.HtmlDecode(await Ham(dis, ("selectedDistricts", "Çankaya"))));
        Assert.Contains("yalnızca İstanbul için", WebUtility.HtmlDecode(await Ham(dis, ("city", "Bursa"))));

        // Kaydedince e-posta hazırdır, sonraki aramada görünmez
        var html = await Ham(dis, kagithane);
        var alanlar = Regex.Matches(html, "<input type=\"hidden\" name=\"(places\\[[^\"]+)\" value=\"([^\"]*)\"").Select(m => (m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value))).ToArray();
        await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("city", "İstanbul"), ("source", "acik"), ("saveMode", "all")]);
        var l = o.Db(d => d.Leads.Where(x => x.TenantId == id).OrderBy(x => x.GooglePlaceId).ToList());
        Assert.Equal(2, l.Count);
        Assert.Equal(("bir@ornek.com", EmailStatuses.Found, "Kâğıthane", "Sokak 1, Çağlayan Mah., Kâğıthane/İstanbul"), (l[0].Email, l[0].EmailStatus, l[0].District, l[0].Address));
        Assert.Null(l[1].Email);
        Assert.Contains("2 firma zaten listenizde", WebUtility.HtmlDecode(await Ham(dis, kagithane)));

        Assert.Equal(hak, o.Db(d => d.TenantUsages.Where(x => x.TenantId == id).Sum(x => x.SearchCount)));
        Assert.DoesNotContain(o.Ag.Istekler, x => x.Adres.Contains("places.googleapis"));

        // Google aynı firmayı başka kimlikle verirse telefonundan tanınır; çöpteyse eski kaydı geri gelir
        (string, string)[] google = [("places[0].PlaceId", "g1"), ("places[0].CompanyName", "Beyaz"), ("places[0].Phone", "(0212) 000 00 01"), ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "all")];
        await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", google);
        Assert.Equal(2, o.Db(d => d.Leads.Count(x => x.TenantId == id)));
        o.Sql($"UPDATE Leads SET DeletedAt = {DateTime.Now}, UnsubscribedAt = {DateTime.Now} WHERE Id = {l[0].Id}");
        await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", google);
        Assert.NotNull(o.Db(d => d.Leads.Single(x => x.Id == l[0].Id)).UnsubscribedAt);
        Assert.Equal(2, o.Db(d => d.Leads.IgnoreQueryFilters().Count(x => x.TenantId == id)));
    }

    [Fact]
    public void Her_hazir_sektorun_ucretsiz_aramada_karsiligi_var() =>
        Assert.Equal(SectorOptions.All.SelectMany(x => x.Names).Order(), AcikVeriSektor.Hepsi.Keys.Order());

    [Fact]
    public async Task Arama_siniri_ve_google_hatasi()
    {
        o.Ag.Yanit = Google;
        var (t, id, _) = await o.MusteriAsync();
        async Task<string> Ara(params string[] s) => WebUtility.HtmlDecode(await (await t.Gonder("/firma-ara", Arama(s))).Content.ReadAsStringAsync());

        Assert.Contains("en fazla 30", await Ara([.. Enumerable.Range(1, 31).Select(i => $"S{i}")]));
        var kismi = await Ara("Bozuk", "Kafe");
        Assert.Contains("2 aramadan 1 tanesi yapılamadı", kismi);
        Assert.Contains("Kafe", kismi);
        Assert.DoesNotContain("gizli ayrinti", await Ara("Bozuk"));
        Assert.Equal(1, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SearchCount)); // yapılamayan arama haktan düşmez

        o.Sql($"UPDATE TenantUsages SET SearchCount = 99 WHERE TenantId = {id}");
        o.Ag.Istekler.Clear();
        Assert.Contains("hakkınız yetmiyor", await Ara("Kafe", "Berber"));
        Assert.Empty(o.Ag.Istekler);
    }

    [Fact]
    public async Task Derin_arama_sayfalari_gezer_listedekini_gostermez_mahalleleri_ayri_tarar()
    {
        o.Ag.Yanit = (_, govde) =>
        {
            var g = JsonDocument.Parse(govde).RootElement;
            var sayfa = g.TryGetProperty("pageToken", out var j) ? int.Parse(j.GetString()!) : 1;
            var sorgu = g.GetProperty("textQuery").GetString()!;
            var son = sorgu.Contains("Fatih") ? 1 : sorgu.StartsWith("Az") ? 2 : 3;
            var yer = Enumerable.Range(0, 20).Select(i => new { id = $"{sorgu}-{sayfa}-{i}", displayName = new { text = $"Firma {sayfa}-{i}" }, formattedAddress = i % 2 == 0 ? "Fatih, Ana Cd. No:1, 34885 Sancaktepe/İstanbul" : "Eyüp Sultan Mah., Işık Sk. No:2, 34885 Sancaktepe/İstanbul" });
            return (HttpStatusCode.OK, sayfa < son ? JsonSerializer.Serialize(new { places = yer, nextPageToken = $"{sayfa + 1}" }) : JsonSerializer.Serialize(new { places = yer }));
        };
        var (t, id, _) = await o.MusteriAsync();
        int Hak() => o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SearchCount);
        async Task<string> Ara(string sektor, string derinlik, string mahalle = "") => WebUtility.HtmlDecode(await (await t.Gonder("/firma-ara", [.. Arama(sektor), ("selectedDistricts", "Sancaktepe"), ("depth", derinlik), ("neighborhood", mahalle)])).Content.ReadAsStringAsync());

        var html = await Ara("Kafe", "3");
        Assert.Contains("60 yeni firma", html);
        Assert.Contains("data-mahalle=\"Eyüp Sultan\"", html);
        Assert.Contains("data-mahalle=\"Fatih\"", html);
        Assert.Equal(3, Hak());
        Assert.Contains("40 yeni firma", await Ara("Az", "9")); // iki sayfa çıktı, üçüncünün hakkı geri verildi
        Assert.Equal(5, Hak());

        // Kaydedilen firma bir daha gösterilmez
        var alanlar = Regex.Matches(html, "<input type=\"hidden\" name=\"(places\\[[^\"]+)\" value=\"([^\"]*)\"").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToArray();
        var y = WebUtility.HtmlDecode(await (await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "selected"), ("selectedIndexes", "0"), ("selectedIndexes", "1")])).Content.ReadAsStringAsync());
        Assert.Contains("2 firma kaydedildi", y);
        Assert.Contains("58 yeni firma", y);
        html = await Ara("Kafe", "3");
        Assert.Contains("58 yeni firma", html);
        Assert.Contains("2 firma zaten listenizde", html);

        o.Ag.Istekler.Clear();
        await Ara("Berber", "1", "Fatih, Merve");
        Assert.Equal(2, o.Ag.Istekler.Count(x => x.Adres.Contains("places")));
        Assert.Contains(o.Ag.Istekler, x => JsonDocument.Parse(x.Govde).RootElement.GetProperty("textQuery").GetString() == "Berber Merve Sancaktepe İstanbul Türkiye");
    }

    [Theory]
    [InlineData("API_KEY_INVALID", "anahtarı geçersiz")]
    [InlineData("BILLING_DISABLED", "faturalandırma")]
    [InlineData("SERVICE_DISABLED", "Places API (New)")]
    [InlineData("API_KEY_HTTP_REFERRER_BLOCKED", "web sitesi")]
    public async Task Yonetici_google_hatasinin_nedenini_gorur(string kod, string beklenen)
    {
        o.Ag.Yanit = (_, _) => (HttpStatusCode.Forbidden, "{\"error\":{\"details\":[{\"reason\":\"" + kod + "\"}]}}");
        var y = await o.YoneticiAsync();
        Assert.Contains(beklenen, WebUtility.HtmlDecode(await (await y.Gonder("/firma-ara", Arama("Kafe"))).Content.ReadAsStringAsync()));
    }

    [Theory]
    [InlineData("{\"error\":{\"message\":\"Denied for api_key:AIzaGizli_1-x now\",\"details\":[{\"reason\":\"NEW_REASON\"}]}}", "Denied for api_key:AIza… now [NEW_REASON]")]
    [InlineData("{\"error\":{\"message\":\"x\",\"details\":[{\"reason\":\"CONSUMER_SUSPENDED\"}]}}", "askıya almış")]
    [InlineData("<html><style>a{}</style><b>403.</b> Forbidden</html>", "403. Forbidden")]
    [InlineData("[]", "kod 403")]
    public void Bilinmeyen_google_hatasi_aciklamasiyla_gorunur(string govde, string beklenen)
    {
        var neden = System.Text.RegularExpressions.Regex.Replace(new GoogleSearchException(403, govde).Reason, @"\s+", " ");
        Assert.Contains(beklenen, neden);
        Assert.DoesNotContain("Gizli", neden);
    }

    [Fact]
    public async Task Paket_firma_siniri_asilamaz()
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Db(d => { d.Leads.AddRange(Enumerable.Range(0, 499).Select(i => new Lead { TenantId = id, CompanyName = $"F{i}" })); return d.SaveChanges(); });
        await t.GonderSayfadan("/firma-ara", "/firma-ara/kaydet", ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "all"),
            ("places[0].PlaceId", "a"), ("places[0].CompanyName", "A"), ("places[1].PlaceId", "b"), ("places[1].CompanyName", "B"));
        Assert.Equal(500, o.Db(d => d.Leads.Count(x => x.TenantId == id)));
    }

    private static readonly (string, string)[] Smtp = [("SmtpHost", "smtp.gmail.com"), ("SmtpPort", "587"), ("MailAddress", "ben@test.co"), ("SenderName", "Ben & Ekip")];

    [Fact]
    public async Task Mail_gider_sifre_sifreli_durur_listeden_cikana_gitmez()
    {
        var (t, id, _) = await o.MusteriAsync();
        var firma = o.Firma(id, "Ali & Oğulları <Ltd>");
        await t.Gonder("/ayarlar/mail", [.. Smtp, ("MailPassword", "cok-gizli")]);
        await t.Gonder("/ayarlar/mail", [.. Smtp, ("MailPassword", "")]); // boş bırakmak silmez
        Assert.Equal("cok-gizli", o.Db(d => d.TenantMailSettings.Single(x => x.TenantId == id).MailPassword));
        Assert.StartsWith("enc:", o.Db(d => d.Database.SqlQuery<string>($"SELECT MailPassword AS Value FROM TenantMailSettings WHERE TenantId = {id}").AsEnumerable().Single()));
        Assert.DoesNotContain("cok-gizli", await t.Oku("/ayarlar/mail"));

        await t.GonderSayfadan("/mail", "/mail/gonder", ("leadId", $"{firma}"), ("subject", "{FirmaAdi} için"), ("body", "Merhaba {FirmaAdi},\r\nikinci satır"));
        Assert.Contains("başarıyla gönderildi", await t.Oku("/mail"));
        var m = o.Mailler.Single(x => x.Subject == "Ali & Oğulları <Ltd> için");
        Assert.Contains("Merhaba Ali &amp; O", m.HtmlBody);
        Assert.Contains("<br>", m.HtmlBody);
        Assert.Equal("Mail Atıldı", o.Db(d => d.Leads.Single(x => x.Id == firma).Status));

        // Maildeki bağlantı: açmak yetmez, onaylamak gerekir
        var cikis = new Uri(WebUtility.HtmlDecode(Regex.Match(m.HtmlBody, "href=\"([^\"]+)\"").Groups[1].Value)).PathAndQuery;
        Assert.Contains("onaylayın", await o.Ac().Oku(cikis));
        Assert.Null(o.Db(d => d.Leads.Single(x => x.Id == firma).UnsubscribedAt));
        await o.Ac().GonderSayfadan(cikis, "/ileti-iptal", ("t", cikis.Split("t=")[1]));
        Assert.NotNull(o.Db(d => d.Leads.Single(x => x.Id == firma).UnsubscribedAt));
        Assert.Contains("geçersiz", await o.Ac().Oku("/ileti-iptal?t=uydurma"));

        await t.GonderSayfadan("/firmalar/ekle", "/mail/gonder", ("leadId", $"{firma}"), ("subject", "tekrar"), ("body", "x"));
        Assert.DoesNotContain(o.Mailler, x => x.Subject == "tekrar");
    }

    [Fact]
    public async Task Gitmeyen_mail_haktan_dusmez_hak_bitince_durur()
    {
        var (t, id, _) = await o.MusteriAsync();
        var firma = o.Firma(id);
        await t.Gonder("/ayarlar/mail", [.. Smtp, ("MailPassword", "x")]);
        Task Gonder(string konu) => t.GonderSayfadan("/mail", "/mail/gonder", ("leadId", $"{firma}"), ("subject", konu), ("body", "y"));

        o.MailHatasi = "sunucu yok";
        await Gonder("hatali");
        o.MailHatasi = null;
        Assert.Contains("sunucu yok", await t.Oku("/mail"));
        Assert.Equal(0, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).MailCount));

        o.Sql($"UPDATE TenantUsages SET MailCount = 99 WHERE TenantId = {id}");
        await Gonder("sonhak");
        await Gonder("fazla");
        Assert.Contains("mail hakkınız doldu", await t.Oku("/mail"));
        Assert.Contains(o.Mailler, x => x.Subject == "sonhak");
        Assert.DoesNotContain(o.Mailler, x => x.Subject == "fazla");
    }

    [Fact]
    public async Task Ayni_anda_gelen_istekler_hakki_asamaz()
    {
        var (_, id, _) = await o.MusteriAsync();
        var sonuc = await Task.WhenAll(Enumerable.Range(0, 60).Select(async _ =>
        {
            using var s = o.Services.CreateScope();
            return await s.ServiceProvider.GetRequiredService<LimitService>().TryConsumeAsync(id, UsageKind.Sms);
        }));
        Assert.Equal(50, sonuc.Count(x => x));
    }

    private static Task SmsAyari(Tarayici t, string saglayici = "Netgsm") =>
        t.Gonder("/ayarlar/sms", ("ProviderName", saglayici), ("Username", "u"), ("Password", "p"), ("Header", "BASLIK"), ("IsActive", "true"));

    private static Task TopluSms(Tarayici t, string mesaj) =>
        t.GonderSayfadan("/sms", "/gonderimler/baslat", ("type", "SMS"), ("targetGroup", "all"), ("message", mesaj), ("consent", "true"));

    private static Task TopluMail(Tarayici t, string konu, string grup = "all") =>
        t.GonderSayfadan("/mail", "/gonderimler/baslat", ("type", "Mail"), ("targetGroup", grup), ("subject", konu), ("message", "Merhaba {FirmaAdi}"), ("consent", "true"));

    private Task Bitsin(int musteri) => Bekle(() => o.Db(d => d.BulkJobs.Any(x => x.TenantId == musteri) && !d.BulkJobs.Any(x => x.TenantId == musteri && x.Status == BulkJob.Running)));

    private static async Task Bekle(Func<bool> kosul)
    {
        for (var i = 0; i < 300; i++)
        {
            if (kosul()) return;
            await Task.Delay(50);
        }
        Assert.Fail("15 saniyede bitmedi");
    }

    [Fact]
    public async Task Toplu_sms_yalnizca_uygun_firmalara_bir_kez_gider()
    {
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, "00 987");
        var (t, id, _) = await o.MusteriAsync();
        await SmsAyari(t);
        o.Firma(id, "Cep 1", "0532 111 22 33");
        o.Firma(id, "Cep 2", "+90 541 111 22 33");
        o.Firma(id, "Sabit hat", "0212 111 22 33");
        var cikan = o.Firma(id, "Çıkan", "0555 111 22 33");
        o.Sql($"UPDATE Leads SET UnsubscribedAt = CURRENT_TIMESTAMP WHERE Id = {cikan}");
        o.Ag.Istekler.Clear();

        await TopluSms(t, "Kampanya");
        await Bitsin(id);
        Assert.Contains("2 firma · 2 gitti · 0 gitmedi", await t.Oku("/gonderimler"));
        Assert.Equal(["5321112233", "5411112233"], o.Ag.Istekler.Select(x => Regex.Match(x.Adres, "gsmno=(\\d+)").Groups[1].Value).Order());

        await TopluSms(t, "Kampanya");
        Assert.Equal(2, o.Ag.Istekler.Count);
        Assert.Equal(2, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SmsCount));
    }

    [Fact]
    public async Task Yanlis_sms_ayari_butun_listeyi_denemez()
    {
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, "30");
        var (t, id, _) = await o.MusteriAsync();
        await SmsAyari(t);
        for (var i = 0; i < 6; i++) o.Firma(id, $"F{i}", $"0532 111 22 3{i}");
        o.Ag.Istekler.Clear();
        await TopluSms(t, "M");
        await Bitsin(id);
        Assert.Contains("işlem durduruldu", await t.Oku("/gonderimler"));
        Assert.Equal(3, o.Ag.Istekler.Count);
        Assert.Equal(0, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SmsCount));
    }

    [Theory]
    [InlineData("Mutlucell", "$123#1.0", true)]
    [InlineData("Mutlucell", "23", false)]
    [InlineData("Verimor", "4567", true)]
    [InlineData("IletiMerkezi", "<response><status><code>200</code></status></response>", true)]
    [InlineData("IletiMerkezi", "<response><status><code>401</code></status></response>", false)]
    public async Task Saglayici_yaniti_dogru_okunur(string saglayici, string yanit, bool basarili)
    {
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, yanit);
        var (t, id, _) = await o.MusteriAsync();
        await SmsAyari(t, saglayici);
        var firma = o.Firma(id);
        o.Ag.Istekler.Clear();
        await t.GonderSayfadan("/sms", "/sms/gonder", ("leadId", $"{firma}"), ("message", "Merhaba"));
        Assert.Equal(basarili, o.Db(d => d.SmsLogs.Single(x => x.LeadId == firma).IsSuccess));
        Assert.Contains(saglayici == "Verimor" ? "905321112233" : "5321112233", o.Ag.Istekler.Single().Govde);
    }

    [Fact]
    public async Task Sablon_gizlenir_eklenir_ve_sistem_sablonu_korunur()
    {
        var (t, id, _) = await o.MusteriAsync();
        var sistem = o.Db(d => d.MailTemplates.First(x => x.IsSystemTemplate));
        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/gizle", ("id", $"{sistem.Id}"));
        Assert.DoesNotContain(sistem.TemplateName, await t.Oku("/mail"));
        await t.GonderSayfadan("/mail-sablonlari", "/mail-sablonlari/sil", ("id", $"{sistem.Id}"));
        await t.Gonder("/mail-sablonlari/ekle", ("TemplateName", "Benim"), ("Subject", "K"), ("Body", "G"), ("IsSystemTemplate", "true"));
        Assert.False(o.Db(d => d.MailTemplates.Single(x => x.TenantId == id).IsSystemTemplate));
        Assert.True(o.Db(d => d.MailTemplates.Any(x => x.Id == sistem.Id)));
    }

    [Theory]
    [InlineData("0532 111 22 33", "5321112233")]
    [InlineData("+90 (532) 111 22 33", "5321112233")]
    [InlineData("(0212) 111 22 33", null)]
    [InlineData("0850 111 22 33", null)]
    [InlineData("444 1 444", null)]
    [InlineData(null, null)]
    public void Cep_numarasi(string? girdi, string? beklenen) => Assert.Equal(beklenen, Phone.ToMobile(girdi));

    [Theory]
    [InlineData("ornek.com", "https://ornek.com/")]
    [InlineData("http://ornek.com/a", "http://ornek.com/a")]
    [InlineData("javascript:alert(1)", "#")]
    [InlineData("data:text/html,x", "#")]
    public void Guvenli_adres(string girdi, string beklenen) => Assert.Equal(beklenen, Text.SafeUrl(girdi));

    [Fact]
    public async Task Turkce_harfli_arama_ve_excel_aktarimi()
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Db(d =>
        {
            d.Leads.Add(new Lead { TenantId = id, CompanyName = "IŞIK İnşaat; Şti", City = "İstanbul", Notes = "=1+1", Rating = 4.5m });
            d.Leads.Add(new Lead { TenantId = id, CompanyName = "Başka Firma" });
            return d.SaveChanges();
        });
        foreach (var arama in new[] { "ışık", "isik", "İNŞAAT", "istanbul", "ISTANBUL" })
        {
            var html = await t.Oku("/firmalar?search=" + Uri.EscapeDataString(arama));
            Assert.Contains("IŞIK İnşaat", html);
            Assert.DoesNotContain("Başka Firma", html);
        }
        var y = await t.Al("/firmalar/excel?search=istanbul");
        var bayt = await y.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bayt[..3]);
        var satirlar = System.Text.Encoding.UTF8.GetString(bayt[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, satirlar.Length);
        Assert.StartsWith("\"IŞIK İnşaat; Şti\";", satirlar[1]);
        Assert.Contains(";4,5;", satirlar[1]);
        Assert.Contains(";'=1+1;", satirlar[1]);
    }

    [Fact]
    public async Task Eposta_firma_sitesinde_bulunur()
    {
        o.Siteler.Yanit = (adres, _) => new Uri(adres) switch
        {
            { Host: "ana.com.tr", AbsolutePath: "/" } => (HttpStatusCode.OK, "<img src='logo@2x.png'><a href='mailto:ajans@gmail.com'>a</a> INFO@ana.com.tr"),
            { Host: "iletisimli.com", AbsolutePath: "/" } => (HttpStatusCode.OK, "<a href='/bize-ulasin/iletisim.html'>İletişim</a>"),
            { Host: "iletisimli.com", AbsolutePath: "/bize-ulasin/iletisim.html" } => (HttpStatusCode.OK, "satis(at)iletisimli.com"),
            { Host: "yok.com" } => (HttpStatusCode.OK, "merhaba"),
            _ => (HttpStatusCode.InternalServerError, "")
        };
        var (t, id, _) = await o.MusteriAsync();
        string[] siteler = ["ana.com.tr", "https://iletisimli.com/", "yok.com", "bozuk.com", ""];
        o.Db(d => { d.Leads.AddRange(siteler.Select(x => new Lead { TenantId = id, CompanyName = x + "!", Website = x })); return d.SaveChanges(); });
        Assert.Contains("E-posta Bul (4)", await t.Oku("/firmalar"));
        await t.GonderSayfadan("/firmalar/ekle", "/firmalar/eposta-bul");
        for (var i = 0; i < 100 && o.Db(d => d.Leads.Any(x => x.TenantId == id && x.EmailStatus == "Queued")); i++) await Task.Delay(100);
        var l = o.Db(d => d.Leads.Where(x => x.TenantId == id).OrderBy(x => x.Id).ToList());
        Assert.Equal(["info@ana.com.tr", "satis@iletisimli.com", null, null, null], l.Select(x => x.Email));
        Assert.Equal(["Found", "Found", "NotFound", "Error", null], l.Select(x => x.EmailStatus));
        o.Siteler.Yanit = (_, _) => (HttpStatusCode.OK, "");
    }

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("104.247.162.18", true)]
    [InlineData("192.0.78.1", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700::1", true)]
    public void Ic_aga_baglanilmaz(string ip, bool beklenen) => Assert.Equal(beklenen, PublicOnlyHandler.IsPublic(IPAddress.Parse(ip)));

    [Fact]
    public async Task Ic_adrese_istek_reddedilir()
    {
        using var c = new HttpClient(PublicOnlyHandler.Create());
        await Assert.ThrowsAsync<HttpRequestException>(() => c.GetAsync("http://127.0.0.1/"));
        await Assert.ThrowsAsync<HttpRequestException>(() => c.GetAsync("http://localhost/"));
    }

    [Fact]
    public async Task Cloudflare_ile_gizlenmis_adres_okunur()
    {
        await Task.CompletedTask;
        var gizli = "2a" + Convert.ToHexString("info@firma.com"u8.ToArray().Select(b => (byte)(b ^ 0x2a)).ToArray());
        Assert.Equal("info@firma.com", EmailFinder.Pick($"<span data-cfemail=\"{gizli}\">", "firma.com"));
    }

    [Fact]
    public async Task Gunluk_yedek_acilabilir()
    {
        var (_, id, _) = await o.MusteriAsync();
        o.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<BackupService>().Single().Run();
        var yedek = Directory.GetFiles(Path.Combine(o.Klasor, "yedekler"), "gunluk-*.db").Single();
        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={yedek};Mode=ReadOnly");
        c.Open();
        using var k = c.CreateCommand();
        k.CommandText = $"SELECT COUNT(*) FROM Tenants WHERE Id = {id}";
        Assert.Equal(1L, k.ExecuteScalar());
    }

    [Fact]
    public async Task Tanitim_ve_yasal_sayfalar_girissiz_acilir_demo_talebi_yoneticiye_duser()
    {
        var y = await o.YoneticiAsync();
        var sayfa = await o.Ac().Oku("/");
        Assert.Contains("Yeni müşterin radarında.", WebUtility.HtmlDecode(sayfa));
        Assert.Contains("499 TL", sayfa);
        foreach (var yol in new[] { "/gizlilik", "/kullanim-sartlari", "/satis-ve-iade", "/kayit" }) await o.Ac().Oku(yol);
        Assert.Equal("/panel", (await y.Al("/")).Headers.Location?.OriginalString);

        (string, string)[] talep = [("fullName", "Demo İsteyen"), ("companyName", "X"), ("email", "demo@test.co"), ("phone", "0532")];
        var t = o.Ac();
        await t.GonderSayfadan("/", "/demo-iste", talep);
        Assert.Contains("Talebiniz bize ulaştı", await t.Oku("/"));
        await o.Ac().GonderSayfadan("/", "/demo-iste", [.. talep, ("website", "bot")]);
        await o.Ac().GonderSayfadan("/", "/demo-iste", ("fullName", "Eksik"));
        Assert.Equal(1, o.Db(d => d.DemoRequests.Count()));

        Assert.Contains("1 yeni talep", await y.Oku("/yonetim"));
        Assert.Contains("Demo İsteyen", await y.Oku("/yonetim/talepler"));
        await y.GonderSayfadan("/yonetim/talepler", "/yonetim/talepler/tamam", ("id", $"{o.Db(d => d.DemoRequests.Single().Id)}"));
        Assert.True(o.Db(d => d.DemoRequests.Single().IsHandled));
    }

    [Fact]
    public async Task Sartlar_onaylanmadan_kayit_olmaz()
    {
        var (_, _, eposta) = await o.MusteriAsync();
        Assert.NotNull(o.Db(d => d.AppUsers.Single(x => x.Email == eposta).TermsAcceptedAt));
        o.Services.GetRequiredService<AttemptLimiter>().Reset("kayit:-");
        var y = await o.Ac().Gonder("/kayit", ("companyName", "X"), ("fullName", "Y"), ("email", "onaysiz@test.co"), ("password", Ortam.Sifre));
        Assert.Contains("şartlarını kabul edin", WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync()));
        Assert.False(o.Db(d => d.AppUsers.Any(x => x.Email == "onaysiz@test.co")));
    }

    [Fact]
    public async Task Toplu_mail_kisisellesir_ayni_adrese_ve_ikinci_kez_gitmez()
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Firma(id, "Birinci", eposta: "a@ornek.com");
        o.Firma(id, "Şube", eposta: "A@ornek.com ");
        o.Firma(id, "İkinci", eposta: "b@ornek.com");
        o.Firma(id, "Bozuk", eposta: "bozuk adres");
        o.Firma(id, "Mailsiz", eposta: null);
        await TopluMail(t, "ayarsiz");
        Assert.Contains("Mail ayarları eksik", await t.Oku("/mail"));
        await t.Gonder("/ayarlar/mail", [.. Smtp, ("MailPassword", "x")]);
        await t.GonderSayfadan("/mail", "/gonderimler/baslat", ("type", "Mail"), ("targetGroup", "all"), ("subject", "izinsiz"), ("message", "x"));
        Assert.Contains("izni kutusunu", await t.Oku("/mail"));

        await TopluMail(t, "{FirmaAdi} teklif");
        await Bitsin(id);
        Assert.Contains("3 firma · 2 gitti · 1 gitmedi", await t.Oku("/gonderimler"));
        Assert.Contains("e-posta adresi geçersiz", await t.Oku($"/gonderimler/detay/{o.Db(d => d.BulkJobs.Single(x => x.TenantId == id).Id)}"));
        lock (o.Mailler)
        {
            Assert.Single(o.Mailler, x => x.Subject == "İkinci teklif");
            Assert.Single(o.Mailler, x => x.Subject is "Birinci teklif" or "Şube teklif");
        }
        Assert.Equal(2, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).MailCount));

        // Başka müşteri bu gönderimi göremez, durduramaz
        var (baska, _, _) = await o.MusteriAsync();
        Assert.Equal("/gonderimler", (await baska.Al($"/gonderimler/detay/{o.Db(d => d.BulkJobs.Single(x => x.TenantId == id).Id)}")).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Toplu_gonderim_hak_bitince_durur_firma_silinince_bozulmaz()
    {
        var (t, id, _) = await o.MusteriAsync();
        await t.Gonder("/ayarlar/mail", [.. Smtp, ("MailPassword", "x")]);
        for (var i = 0; i < 4; i++) o.Firma(id, $"H{i}", eposta: $"h{i}@ornek.com");
        var plan = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Starter").MailLimit);
        o.Sql($"INSERT INTO TenantUsages (TenantId, Period, SearchCount, MailCount, SmsCount) VALUES ({id}, {DateTime.Now.ToString("yyyyMM")}, 0, {plan - 1}, 0)");
        await TopluMail(t, "hak");
        await Bitsin(id);
        var sayfa = await t.Oku("/gonderimler");
        Assert.Contains("4 firma · 1 gitti · 0 gitmedi", sayfa);
        Assert.Contains("mail hakkınız doldu", sayfa);
        await t.GonderSayfadan("/firmalar/ekle", "/firmalar/sil", ("id", $"{o.Db(d => d.Leads.First(x => x.TenantId == id).Id)}"));
        Assert.Contains("4 firma", await t.Oku("/gonderimler")); // çöp kutusu geçmişi eksiltmez
        var firma = o.Db(d => d.Leads.IgnoreQueryFilters().Single(x => x.TenantId == id && x.DeletedAt != null).Id);
        await t.GonderSayfadan("/firmalar/cop-kutusu", "/firmalar/kalici-sil", ("id", $"{firma}"));
        Assert.Contains("3 firma", await t.Oku("/gonderimler"));
    }

    [Fact]
    public async Task Sms_sablonu_eklenir_firma_adi_yazilir_uzayan_mesaj_gitmez()
    {
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, "00 987");
        var (t, id, _) = await o.MusteriAsync();
        await SmsAyari(t);
        await t.Gonder("/sms-sablonlari/ekle", ("templateName", "x"), ("message", "y")); // sayfası yok: güvenlik kodu da yok
        await t.GonderSayfadan("/sms-sablonlari", "/sms-sablonlari/ekle", ("templateName", "Tanışma"), ("message", "Merhaba {FirmaAdi}"));
        Assert.Contains("Tanışma", await t.Oku("/sms-sablonlari"));
        var firma = o.Firma(id, "Kısa Ad");
        Assert.Contains("Merhaba {FirmaAdi}", await t.Oku("/sms"));
        await t.GonderSayfadan("/sms", "/sms/gonder", ("leadId", $"{firma}"), ("message", "Merhaba {FirmaAdi}"));
        Assert.Equal("Merhaba Kısa Ad", o.Db(d => d.SmsLogs.Single(x => x.LeadId == firma).Message));
        var uzun = o.Firma(id, new string('U', 170));
        await t.GonderSayfadan("/sms", "/sms/gonder", ("leadId", $"{uzun}"), ("message", "Merhaba {FirmaAdi}"));
        Assert.Contains("en fazla 160", await t.Oku("/sms"));

        var sablon = o.Db(d => d.SmsTemplates.Single(x => x.TenantId == id).Id);
        var (baska, _, _) = await o.MusteriAsync();
        Assert.DoesNotContain("Tanışma", await baska.Oku("/sms-sablonlari"));
        await baska.GonderSayfadan("/sms-sablonlari", "/sms-sablonlari/sil", ("id", $"{sablon}"));
        Assert.Equal(1, o.Db(d => d.SmsTemplates.Count(x => x.Id == sablon)));
        await t.GonderSayfadan("/sms-sablonlari", "/sms-sablonlari/sil", ("id", $"{sablon}"));
        Assert.Equal(0, o.Db(d => d.SmsTemplates.Count(x => x.Id == sablon)));
    }
}

public class AcilisTestleri
{
    [Fact]
    public async Task Veritabani_yoksa_503_doner_ve_neden_yazar()
    {
        using var o = new Ortam();
        Directory.CreateDirectory(o.Veritabani); // dosya açılamaz
        var y = await o.Ac().Al("/saglik");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, y.StatusCode);
        Assert.Contains("açılamadı", await y.Content.ReadAsStringAsync());
        Assert.Contains("FirmaRadar hazırlanıyor", await (await o.Ac().Al("/")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Baska_surumun_veritabanina_dokunmaz()
    {
        using var ilk = new Ortam();
        await ilk.YoneticiAsync();
        ilk.Sql($"INSERT INTO __EFMigrationsHistory VALUES ('29990101000000_Gelecek', '10.0.16')");
        using var ikinci = new Ortam { Klasor = ilk.Klasor };
        var y = await ikinci.Ac().Al("/saglik");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, y.StatusCode);
        Assert.Contains("daha yeni bir sürümüne ait", await y.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Varsayilan_sifreli_yonetici_kapatilir_ve_kurulum_istenir()
    {
        using var ilk = new Ortam();
        await ilk.YoneticiAsync();
        ilk.Sql($"UPDATE AppUsers SET PasswordHash = {PasswordHelper.Hash("Admin123!")}");
        using var ikinci = new Ortam { Klasor = ilk.Klasor };
        Assert.Equal("/kurulum", (await ikinci.Ac().Al("/giris")).Headers.Location?.OriginalString);
        Assert.Contains("kodu hatalı", WebUtility.HtmlDecode(await (await ikinci.Ac().Gonder("/kurulum", ("code", "YANLIS"), ("fullName", "a"), ("email", "a@b.co"), ("password", Ortam.Sifre))).Content.ReadAsStringAsync()));
        await (await ikinci.YoneticiAsync()).Oku("/yonetim"); // aynı e-postayla yeniden açılır
    }
}

/// <summary>Bütün siteyi etkileyen ayarlar; her test kendi ortamını açar.</summary>
public class SiteAyariTestleri
{
    private static Task Ayarla(Tarayici y, params (string, string)[] a) => y.GonderSayfadan("/yonetim/ayarlar", "/yonetim/ayarlar", a);

    private static readonly (string, string)[] Posta = [("KayitAcik", "1"), ("SmtpHost", "smtp.test.co"), ("SmtpPort", "587"), ("SmtpAdres", "sistem@test.co"), ("SmtpSifre", "posta-gizli")];
    private static readonly (string, string)[] Paytr = [("KayitAcik", "1"), ("PaytrNo", "123"), ("PaytrKey", "anahtar"), ("PaytrSalt", "tuz")];

    private static async Task<string> Metin(HttpResponseMessage y) => WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync());

    [Fact]
    public async Task Aylik_google_siniri_dolunca_istek_gitmez()
    {
        using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, id, _) = await o.MusteriAsync();
        var bozuk = false;
        o.Ag.Yanit = (_, _) => bozuk ? (HttpStatusCode.Forbidden, "{}") : (HttpStatusCode.OK, "{\"places\":[{\"id\":\"a\"}],\"nextPageToken\":\"x\"}");
        Task<string> Ara(Tarayici kim, string derinlik, params string[] s) => Metin2(kim.Gonder("/firma-ara", [("country", "Türkiye"), ("countryPlaceId", "TR"), ("depth", derinlik), .. s.Select(x => ("selectedSectors", x))]));
        static async Task<string> Metin2(Task<HttpResponseMessage> y) => WebUtility.HtmlDecode(await (await y).Content.ReadAsStringAsync());
        int Giden() => o.Ag.Istekler.Count(x => x.Adres.Contains("places"));
        o.Ag.Istekler.Clear();

        Assert.Contains("950 / 950", await y.Oku("/firma-ara"));
        await Ayarla(y, ("KayitAcik", "1"), ("GoogleSinir", "5"));
        await Ara(y, "3", "Kafe");
        Assert.Contains("2 / 5", await y.Oku("/firma-ara"));

        // Sığmayan arama hiç başlamaz, müşterinin hakkı da düşmez
        Assert.Contains("çok geniş", await Ara(t, "3", "Kafe"));
        Assert.Equal(3, Giden());
        Assert.False(o.Db(d => d.TenantUsages.Any(x => x.TenantId == id && x.SearchCount > 0)));

        // Google'ın geri çevirdiği istek sayılmaz
        bozuk = true;
        await Ara(y, "1", "Kafe");
        bozuk = false;
        Assert.Contains("2 / 5", await y.Oku("/firma-ara"));

        await Ara(t, "1", "Kafe", "Berber");
        var once = Giden();
        Assert.Contains("ay başında yeniden açılacak", await Ara(t, "1", "Kafe"));
        Assert.Equal(once, Giden());

        // Müşteri payı dolunca yönetici aramaya devam eder; toplam dolunca müşteri payı boşa harcanmaz
        await Ayarla(y, ("KayitAcik", "1"), ("GoogleSinir", "20"), ("GoogleMusteriSinir", "3"));
        await Ara(t, "1", "Kafe");
        Assert.Contains("ay başında yeniden açılacak", await Ara(t, "1", "Kafe"));
        once = Giden();
        await Ara(y, "1", "Kafe");
        Assert.Equal(once + 1, Giden());
        var pay = o.Services.GetRequiredService<GoogleQuota>();
        Assert.Equal((0, 13), (await pay.RemainingAsync(true), await pay.RemainingAsync()));
        await Ayarla(y, ("KayitAcik", "1"), ("GoogleSinir", "7"), ("GoogleMusteriSinir", "9"));
        Assert.False(await pay.TryUseAsync(true));
        await Ayarla(y, ("KayitAcik", "1"), ("GoogleSinir", "50"), ("GoogleMusteriSinir", "9"));
        Assert.Equal(6, await pay.RemainingAsync(true));

        // Aynı anda gelenler sınırı aşamaz
        await Ayarla(y, ("KayitAcik", "1"), ("GoogleSinir", "11"));
        var kota = o.Services.GetRequiredService<GoogleQuota>();
        Assert.Equal(4, (await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => kota.TryUseAsync())))).Count(x => x));
    }

    [Fact]
    public async Task Ayarlar_kaydedilir_gizliler_sifrelenir_kayit_kapanir()
    {
        using var o = new Ortam();
        var y = await o.YoneticiAsync();
        await Ayarla(y, [.. Posta, .. Paytr[1..], ("Unvan", "Deneme A.Ş."), ("DestekEposta", "destek@test.co")]);
        await Ayarla(y, ("Unvan", "Deneme A.Ş."), ("SmtpHost", "smtp.test.co"), ("SmtpAdres", "sistem@test.co"), ("GoogleKey", "yeni-google")); // gizliler boş: silinmez, kayıt kapanır
        var sayfa = await y.Oku("/yonetim/ayarlar");
        Assert.DoesNotContain("posta-gizli", sayfa);
        Assert.DoesNotContain("yeni-google", sayfa);
        Assert.Contains("https://localhost/odeme/bildirim", sayfa);
        foreach (var k in new[] { "SmtpSifre", "PaytrKey", "PaytrSalt", "GoogleKey" })
            Assert.StartsWith("enc:", o.Db(d => d.SystemSettings.Single(x => x.Key == k).Value));
        Assert.Equal("posta-gizli", o.Services.GetRequiredService<SiteSettings>().SystemMail!.MailPassword);
        Assert.Equal("yeni-google", o.Services.GetRequiredService<SiteSettings>().GoogleKey);
        Assert.Contains("Deneme A.Ş.", await o.Ac().Oku("/satis-ve-iade"));
        Assert.Equal("/giris", (await o.Ac().Al("/kayit")).Headers.Location?.OriginalString);
        Assert.DoesNotContain("/kayit", await o.Ac().Oku("/"));
        await y.GonderSayfadan("/yonetim/ayarlar", "/yonetim/deneme-maili");
        Assert.Contains("gönderildi", await y.Oku("/yonetim/ayarlar"));
        Assert.Single(o.Mailler);
        Assert.Contains("Site ayarları güncellendi", await y.Oku("/yonetim/kayitlar"));
    }

    [Fact]
    public async Task Bakimda_musteri_giremez_yonetici_girer()
    {
        using var o = new Ortam();
        var (t, _, _) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        await Ayarla(y, ("KayitAcik", "1"), ("Bakim", "1"));
        var r = await t.Al("/firmalar");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Contains("bakım yapıyoruz", await Metin(r));
        await y.Oku("/firmalar");
        await o.Ac().Oku("/");
        await Ayarla(y, ("KayitAcik", "1"));
        await t.Oku("/firmalar");
    }

    [Fact]
    public async Task Sifre_sifirlama_baglantisi_bir_kez_calisir()
    {
        using var o = new Ortam();
        var (eski, _, eposta) = await o.MusteriAsync();
        Assert.Equal("/giris", (await o.Ac().Al("/sifremi-unuttum")).Headers.Location?.OriginalString); // mail ayarı yok
        await Ayarla(await o.YoneticiAsync(), Posta);
        Assert.Contains("/sifremi-unuttum", await o.Ac().Oku("/giris"));

        await o.Ac().Gonder("/sifremi-unuttum", ("email", "olmayan@test.co"));
        await o.Ac().Gonder("/sifremi-unuttum", ("email", eposta));
        for (var i = 0; i < 100 && o.Mailler.Count == 0; i++) await Task.Delay(50);
        var mail = Assert.Single(o.Mailler);
        Assert.Equal(eposta, mail.To.Mailboxes.Single().Address);
        var yol = new Uri(Regex.Match(mail.TextBody, @"https://\S+").Value).PathAndQuery;
        var kod = yol.Split("t=")[1];
        Assert.NotEqual(kod, o.Db(d => d.PasswordResetTokens.Single().TokenHash));

        Assert.Contains("en az 8", await Metin(await o.Ac().GonderSayfadan(yol, "/sifre-yenile", ("t", kod), ("password", "kisa"))));
        Assert.Equal("/giris", (await o.Ac().GonderSayfadan(yol, "/sifre-yenile", ("t", kod), ("password", "Yepyeni-Sifre-9"))).Headers.Location?.OriginalString);
        Assert.Equal("/giris?donus=/firmalar", (await eski.Al("/firmalar")).Headers.Location?.OriginalString); // açık oturumlar kapanır
        await o.GirisAsync(eposta, "Yepyeni-Sifre-9");
        Assert.Contains("geçersiz", await o.Ac().Oku(yol));

        await o.Ac().Gonder("/sifremi-unuttum", ("email", eposta));
        o.Sql($"UPDATE PasswordResetTokens SET ExpiresAt = '2020-01-01 00:00:00'");
        Assert.False(o.Db(d => d.PasswordResetTokens.Any(x => x.UsedAt == null && x.ExpiresAt > DateTime.Now)));
    }

    [Fact]
    public async Task Odeme_paketi_bir_kez_acar_sahte_ve_eksik_bildirim_acmaz()
    {
        using var o = new Ortam();
        var (t, id, eposta) = await o.MusteriAsync();
        Assert.DoesNotContain("/paketim/ode", await t.Oku("/paketim")); // PayTR ayarı yokken satış kapalı
        await Ayarla(await o.YoneticiAsync(), Paytr);
        o.Sql($"UPDATE TenantSubscriptions SET EndsAt = '2020-01-01 00:00:00' WHERE TenantId = {id}");
        Assert.Contains("Paket seç", await t.Oku("/sure-doldu")); // süresi dolan da satın alabilir

        var pro = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Pro"));
        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, """{"status":"success","token":"tkn1"}""");
        await t.GonderSayfadan("/paketim", "/paketim/ode", ("planId", $"{pro.Id}"));
        Assert.Contains("sözleşmesini onaylayın", await t.Oku("/paketim"));
        var y = await t.GonderSayfadan("/paketim", "/paketim/ode", ("planId", $"{pro.Id}"), ("terms", "true"));
        Assert.Contains("https://www.paytr.com/odeme/guvenli/tkn1", await Metin(y));

        // PayTR'ye giden imza, belgelerindeki sırayla yeniden hesaplanır
        var f = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(o.Ag.Istekler.Single(x => x.Adres.Contains("paytr")).Govde);
        Assert.Equal("149900", f["payment_amount"]);
        Assert.Equal(PaytrService.Sign("anahtar", $"123{f["user_ip"]}{f["merchant_oid"]}{eposta}149900{f["user_basket"]}10TL0tuz"), f["paytr_token"]);

        var no = f["merchant_oid"].ToString();
        async Task<(HttpStatusCode, string)> Bildir(string durum, string tutar, string? imza = null)
        {
            var r = await o.Ac().GonderHam("/odeme/bildirim", ("merchant_oid", no), ("status", durum), ("total_amount", tutar), ("hash", imza ?? PaytrService.Sign("anahtar", no + "tuz" + durum + tutar)));
            return (r.StatusCode, await r.Content.ReadAsStringAsync());
        }
        string Durum() => o.Db(d => d.PaymentOrders.Single(x => x.OrderNo == no).Status);

        Assert.Equal((HttpStatusCode.BadRequest, "hash"), await Bildir("success", "149900", "uydurma"));
        Assert.Equal((HttpStatusCode.OK, "OK"), await Bildir("success", "100"));
        Assert.Equal(PaymentOrder.Pending, Durum());
        Assert.Equal("/sure-doldu", (await t.Al("/firmalar")).Headers.Location?.OriginalString);

        await Task.WhenAll(Bildir("success", "149900"), Bildir("success", "149900"));
        Assert.Equal((HttpStatusCode.OK, "OK"), await Bildir("success", "149900"));
        await Bildir("failed", "0");
        Assert.Equal(PaymentOrder.Paid, Durum());
        var abone = o.Db(d => d.TenantSubscriptions.Single(x => x.TenantId == id && x.IsActive));
        Assert.Equal(pro.Id, abone.SubscriptionPlanId);
        Assert.InRange(abone.EndsAt!.Value, DateTime.Now.AddMonths(1).AddMinutes(-2), DateTime.Now.AddMonths(1));
        await t.Oku("/firmalar");

        // Aynı paketi uzatmak kalan günleri korur
        await t.GonderSayfadan("/paketim", "/paketim/ode", ("planId", $"{pro.Id}"), ("terms", "true"));
        no = o.Db(d => d.PaymentOrders.OrderByDescending(x => x.Id).First().OrderNo);
        await Bildir("success", "149900");
        Assert.Equal(abone.EndsAt.Value.AddMonths(1), o.Db(d => d.TenantSubscriptions.Single(x => x.TenantId == id && x.IsActive).EndsAt));

        o.Ag.Yanit = (_, _) => (HttpStatusCode.OK, """{"status":"failed","reason":"x"}""");
        await t.GonderSayfadan("/paketim", "/paketim/ode", ("planId", $"{pro.Id}"), ("terms", "true"));
        Assert.Contains("şu an açılamıyor", await t.Oku("/paketim"));
        Assert.Contains("SAMEORIGIN", (await o.Ac().Al("/odeme/sonuc")).Headers.GetValues("X-Frame-Options"));
        Assert.Contains("Pro paketi ödendi", await (await o.YoneticiAsync()).Oku("/yonetim/kayitlar"));
    }

    [Fact]
    public async Task Cokme_kaydedilir_ve_yonetici_gorur()
    {
        using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, _, _) = await o.MusteriAsync();
        o.Sql($"ALTER TABLE SmsTemplates RENAME TO Baska");
        var r = await t.Al("/sms-sablonlari");
        Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
        Assert.Contains("Bir sorun oluştu", await Metin(r));
        Assert.Contains("no such table: SmsTemplates", await y.Oku("/yonetim/kayitlar"));
    }

    [Fact]
    public async Task Yarim_kalan_gonderim_yeniden_baslayinca_surer_ikinci_kez_gondermez()
    {
        using var ilk = new Ortam();
        var (_, id, _) = await ilk.MusteriAsync();
        int a = ilk.Firma(id, "Yarım", eposta: "y@ornek.com"), b = ilk.Firma(id, "Bekleyen", eposta: "b@ornek.com");
        using var ikinci = new Ortam { Klasor = ilk.Klasor };
        await ilk.Services.GetRequiredService<BulkWorker>().StopAsync(default);
        ilk.Db(d =>
        {
            d.TenantMailSettings.Add(new TenantMailSetting { TenantId = id, SmtpHost = "x", SmtpPort = 587, MailAddress = "ben@test.co", MailPassword = "p", SenderName = "Ben" });
            d.BulkJobs.Add(new BulkJob { TenantId = id, Subject = "s {FirmaAdi}", Message = "m", SiteUrl = "https://site", Items = [new() { LeadId = a, Status = BulkJobItem.Sending }, new() { LeadId = b }] });
            return d.SaveChanges();
        });
        _ = ikinci.Services;
        for (var i = 0; i < 200 && ikinci.Db(d => d.BulkJobs.Single().Status) == BulkJob.Running; i++) await Task.Delay(50);
        Assert.Equal(BulkJob.Done, ikinci.Db(d => d.BulkJobs.Single().Status));
        var m = Assert.Single(ikinci.Mailler);
        Assert.Equal("s Bekleyen", m.Subject);
        Assert.Contains("https://site/ileti-iptal", m.HtmlBody);
    }
}
