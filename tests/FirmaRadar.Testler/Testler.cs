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
    public async Task Bos_veritabaninda_baslangic_verisi_kurulur()
    {
        await o.YoneticiAsync();
        Assert.Equal("tamam", await o.Ac().Oku("/saglik"));
        Assert.Equal(3, o.Db(d => d.SubscriptionPlans.Count(x => x.SearchLimit > 0)));
        Assert.Equal(SectorOptions.All.Sum(x => x.Names.Length), o.Db(d => d.SectorOptions.Count()));
        Assert.Equal(5, o.Db(d => d.MailTemplates.Count(x => x.IsSystemTemplate)));
        Assert.False(File.Exists(Path.Combine(o.Klasor, "kurulum-kodu.txt")));
        // Kurulum ikinci kez yapılamaz
        Assert.Equal("/Account/Login", (await o.Ac().Al("/Account/Setup")).Headers.Location?.OriginalString);
        // Eski sürümün varsayılan hesabı yok
        Assert.Contains("hatalı", WebUtility.HtmlDecode(await (await o.Ac().Gonder("/Account/Login", ("email", "admin@firmaradar.com"), ("password", "Admin123!"))).Content.ReadAsStringAsync()));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Leads")]
    [InlineData("/Leads/Create")]
    [InlineData("/Search")]
    [InlineData("/Mail")]
    [InlineData("/Sms")]
    [InlineData("/MailTemplates")]
    [InlineData("/MailTemplates/Create")]
    [InlineData("/Settings")]
    [InlineData("/Account/Password")]
    public async Task Sayfalar_acilir_girissiz_kapalidir(string yol)
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Firma(id);
        await t.Oku(yol);
        await (await o.YoneticiAsync()).Oku(yol);
        Assert.Equal("/Account/Login", (await o.Ac().Al(yol)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Musteriye_ozel_ve_yoneticiye_ozel_sayfalar()
    {
        var (t, _, _) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        await t.Oku("/MailSettings");
        await t.Oku("/SmsSettings");
        await y.Oku("/SuperAdmin");
        await y.Oku("/SectorOptions");
        await y.Oku("/SectorOptions/Create");
        Assert.DoesNotContain("href=\"/SuperAdmin\"", await t.Oku("/"));
        await o.Ac().Oku("/Home/Privacy");

        // Müşteri ortak sektör listesine ve yönetime dokunamaz
        var adet = o.Db(d => d.SectorOptions.Count());
        var sektor = o.Db(d => d.SectorOptions.First().Id);
        await t.GonderSayfadan("/Leads/Create", "/SectorOptions/Delete", ("id", $"{sektor}"));
        await t.GonderSayfadan("/Leads/Create", "/SectorOptions/Create", ("Name", "Sızma"), ("IsActive", "true"));
        Assert.Equal(adet, o.Db(d => d.SectorOptions.Count()));
        foreach (var yol in new[] { "/SectorOptions", "/SuperAdmin" })
            Assert.Equal("/", (await t.Al(yol)).Headers.Location?.OriginalString);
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
        var y = await t.GonderHam("/MailSettings", ("SmtpHost", "kotu.example"), ("SmtpPort", "587"));
        Assert.Equal(HttpStatusCode.BadRequest, y.StatusCode);
        Assert.False(o.Db(d => d.TenantMailSettings.Any(x => x.TenantId == id)));
    }

    [Fact]
    public async Task Sifre_denemesi_sinirlanir()
    {
        var (_, _, eposta) = await o.MusteriAsync();
        for (var i = 0; i < 5; i++) await o.Ac().Gonder("/Account/Login", ("email", eposta), ("password", "yanlis"));
        var y = await o.Ac().Gonder("/Account/Login", ("email", eposta), ("password", Ortam.Sifre));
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

        await y.GonderSayfadan("/SuperAdmin", "/SuperAdmin/UpdateTenant", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", "2020-01-01"), ("isActive", "true"));
        Assert.Equal("/Account/Expired", (await t.Al("/Leads")).Headers.Location?.OriginalString);
        Assert.Contains("süreniz doldu", await t.Oku("/Account/Expired"));

        await y.GonderSayfadan("/SuperAdmin", "/SuperAdmin/UpdateTenant", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", ""), ("isActive", "true"));
        Assert.Contains("Pro", await t.Oku("/"));

        await y.GonderSayfadan("/SuperAdmin", "/SuperAdmin/UpdateTenant", ("id", $"{id}"), ("packageName", "Pro"), ("endsAt", ""), ("isActive", "false"));
        Assert.Equal("/Account/Login", (await t.Al("/Leads")).Headers.Location?.OriginalString);
        Assert.Contains("kapalı", WebUtility.HtmlDecode(await (await o.Ac().Gonder("/Account/Login", ("email", eposta), ("password", Ortam.Sifre))).Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Paket_duzenlenir_ve_gecici_sifre_calisir()
    {
        var (t, id, eposta) = await o.MusteriAsync();
        var y = await o.YoneticiAsync();
        var plan = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Enterprise").Id);
        await y.GonderSayfadan("/SuperAdmin", "/SuperAdmin/UpdatePlan", ("id", $"{plan}"), ("leadLimit", "0"), ("searchLimit", "2500"), ("mailLimit", "0"), ("smsLimit", "0"), ("monthlyPrice", "4999,50"));
        Assert.Equal(4999.50m, o.Db(d => d.SubscriptionPlans.Single(x => x.Id == plan).MonthlyPrice));

        var kullanici = o.Db(d => d.AppUsers.Single(x => x.TenantId == id).Id);
        await y.GonderSayfadan("/SuperAdmin", "/SuperAdmin/ResetPassword", ("userId", $"{kullanici}"));
        var gecici = Regex.Match(await y.Oku("/SuperAdmin"), "geçici şifre: ([a-z0-9]{12})").Groups[1].Value;
        Assert.Equal("/Account/Login", (await t.Al("/")).Headers.Location?.OriginalString); // eski oturum kapandı
        var yeni = await o.GirisAsync(eposta, gecici);
        await yeni.Gonder("/Account/Password", ("currentPassword", gecici), ("newPassword", "Yeni-Sifre-22"));
        Assert.Contains("Şifreniz değiştirildi", await yeni.Oku("/Account/Password"));
        await o.GirisAsync(eposta, "Yeni-Sifre-22");
    }

    [Fact]
    public async Task Musteri_baskasinin_firmasini_goremez_degistiremez()
    {
        var (_, a, _) = await o.MusteriAsync();
        var (b, _, _) = await o.MusteriAsync();
        var id = o.Firma(a, "Gizli Firma");
        Assert.Equal("/Leads", (await b.Al($"/Leads/Details/{id}")).Headers.Location?.OriginalString);
        Assert.DoesNotContain("Gizli Firma", await b.Oku("/Leads"));
        foreach (var eylem in new[] { "Delete", "Unsubscribe" })
            await b.GonderSayfadan("/Leads/Create", $"/Leads/{eylem}", ("id", $"{id}"));
        await b.GonderSayfadan("/Leads/Create", "/Leads/Edit", ("Id", $"{id}"), ("CompanyName", "Ele geçti"), ("Status", "Yeni"));
        await b.GonderSayfadan("/Leads/Create", "/Mail/Send", ("leadId", $"{id}"), ("subject", "x"), ("body", "y"));
        var l = o.Db(d => d.Leads.Single(x => x.Id == id));
        Assert.Equal(("Gizli Firma", (DateTime?)null), (l.CompanyName, l.UnsubscribedAt));
        Assert.Empty(o.Mailler.Where(m => m.Subject == "x"));
    }

    [Fact]
    public async Task Firma_eklenir_duzenlenir_silinir_sayfalanir()
    {
        var (t, id, _) = await o.MusteriAsync();
        await t.Gonder("/Leads/Create", ("CompanyName", "Çınar İnşaat"), ("Phone", "0532 000 00 00"), ("Website", "javascript:alert(1)"), ("Status", "Yeni"));
        var l = o.Db(d => d.Leads.Single(x => x.TenantId == id));
        Assert.DoesNotContain("href=\"javascript", await t.Oku($"/Leads/Details/{l.Id}"));
        await t.GonderSayfadan($"/Leads/Edit/{l.Id}", "/Leads/Edit", ("Id", $"{l.Id}"), ("CompanyName", "Çınar Yapı"), ("Status", "Aranacak"));
        Assert.Contains("Çınar Yapı", await t.Oku("/Leads?search=Yapı"));
        await t.GonderSayfadan("/Leads", "/Leads/Delete", ("id", $"{l.Id}"));
        Assert.False(o.Db(d => d.Leads.Any(x => x.TenantId == id)));

        o.Db(d => { d.Leads.AddRange(Enumerable.Range(0, 150).Select(i => new Lead { TenantId = id, CompanyName = $"Toplu-{i:000}", CreatedAt = DateTime.Now.AddMinutes(-i) })); return d.SaveChanges(); });
        var ilk = await t.Oku("/Leads");
        Assert.Contains("page=2", ilk);
        Assert.Contains("Toplu-000", ilk);
        Assert.DoesNotContain("Toplu-120", ilk);
        Assert.Contains("Toplu-120", await t.Oku("/Leads?page=2"));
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
        var y = await t.Gonder("/Search", Arama([.. Enumerable.Range(1, 12).Select(i => $"Sektör{i}")]));
        var html = await y.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, y.StatusCode);

        // Sayfanın kendi formunu, tarayıcının göndereceği gibi gönder
        var alanlar = Regex.Matches(html, "<input type=\"hidden\" name=\"(places\\[[^\"]+)\" value=\"([^\"]*)\"").Select(m => (m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value))).ToArray();
        Assert.Equal(240, alanlar.Count(x => x.Item1.EndsWith(".PlaceId")));
        y = await t.GonderSayfadan("/Search", "/Search/SaveSelected", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("city", "İstanbul"), ("saveMode", "all")]);
        Assert.Contains("240 firma kaydedildi", WebUtility.HtmlDecode(await y.Content.ReadAsStringAsync()));

        var l = o.Db(d => d.Leads.Where(x => x.TenantId == id).ToList());
        Assert.Equal(240, l.Count);
        Assert.All(l, x => Assert.Equal((4.5m, "https://ornek.com/", "İstanbul"), (x.Rating!.Value, x.Website!, x.City!)));
        Assert.Equal(12, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).SearchCount));

        // İkinci kayıtta aynı firmalar atlanır
        await t.GonderSayfadan("/Search", "/Search/SaveSelected", [.. alanlar, ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "all")]);
        Assert.Equal(240, o.Db(d => d.Leads.Count(x => x.TenantId == id)));
    }

    [Fact]
    public async Task Arama_siniri_ve_google_hatasi()
    {
        o.Ag.Yanit = Google;
        var (t, id, _) = await o.MusteriAsync();
        async Task<string> Ara(params string[] s) => WebUtility.HtmlDecode(await (await t.Gonder("/Search", Arama(s))).Content.ReadAsStringAsync());

        Assert.Contains("en fazla 30", await Ara([.. Enumerable.Range(1, 31).Select(i => $"S{i}")]));
        var kismi = await Ara("Bozuk", "Kafe");
        Assert.Contains("2 aramadan 1 tanesi yapılamadı", kismi);
        Assert.Contains("Kafe", kismi);
        Assert.DoesNotContain("gizli ayrinti", await Ara("Bozuk"));

        o.Sql($"UPDATE TenantUsages SET SearchCount = 99 WHERE TenantId = {id}");
        o.Ag.Istekler.Clear();
        Assert.Contains("hakkınız yetmiyor", await Ara("Kafe", "Berber"));
        Assert.Empty(o.Ag.Istekler);
    }

    [Fact]
    public async Task Paket_firma_siniri_asilamaz()
    {
        var (t, id, _) = await o.MusteriAsync();
        o.Db(d => { d.Leads.AddRange(Enumerable.Range(0, 499).Select(i => new Lead { TenantId = id, CompanyName = $"F{i}" })); return d.SaveChanges(); });
        await t.GonderSayfadan("/Search", "/Search/SaveSelected", ("country", "Türkiye"), ("countryPlaceId", "TR"), ("saveMode", "all"),
            ("places[0].PlaceId", "a"), ("places[0].CompanyName", "A"), ("places[1].PlaceId", "b"), ("places[1].CompanyName", "B"));
        Assert.Equal(500, o.Db(d => d.Leads.Count(x => x.TenantId == id)));
    }

    private static readonly (string, string)[] Smtp = [("SmtpHost", "smtp.gmail.com"), ("SmtpPort", "587"), ("MailAddress", "ben@test.co"), ("SenderName", "Ben & Ekip")];

    [Fact]
    public async Task Mail_gider_sifre_sifreli_durur_listeden_cikana_gitmez()
    {
        var (t, id, _) = await o.MusteriAsync();
        var firma = o.Firma(id, "Ali & Oğulları <Ltd>");
        await t.Gonder("/MailSettings", [.. Smtp, ("MailPassword", "cok-gizli")]);
        await t.Gonder("/MailSettings", [.. Smtp, ("MailPassword", "")]); // boş bırakmak silmez
        Assert.Equal("cok-gizli", o.Db(d => d.TenantMailSettings.Single(x => x.TenantId == id).MailPassword));
        Assert.StartsWith("enc:", o.Db(d => d.Database.SqlQuery<string>($"SELECT MailPassword AS Value FROM TenantMailSettings WHERE TenantId = {id}").AsEnumerable().Single()));
        Assert.DoesNotContain("cok-gizli", await t.Oku("/MailSettings"));

        await t.GonderSayfadan("/Mail", "/Mail/Send", ("leadId", $"{firma}"), ("subject", "{FirmaAdi} için"), ("body", "Merhaba {FirmaAdi},\r\nikinci satır"));
        Assert.Contains("başarıyla gönderildi", await t.Oku("/Mail"));
        var m = o.Mailler.Single(x => x.Subject == "Ali & Oğulları <Ltd> için");
        Assert.Contains("Merhaba Ali &amp; O", m.HtmlBody);
        Assert.Contains("<br>", m.HtmlBody);
        Assert.Equal("Mail Atıldı", o.Db(d => d.Leads.Single(x => x.Id == firma).Status));

        // Maildeki bağlantı: açmak yetmez, onaylamak gerekir
        var cikis = new Uri(WebUtility.HtmlDecode(Regex.Match(m.HtmlBody, "href=\"([^\"]+)\"").Groups[1].Value)).PathAndQuery;
        Assert.Contains("onaylayın", await o.Ac().Oku(cikis));
        Assert.Null(o.Db(d => d.Leads.Single(x => x.Id == firma).UnsubscribedAt));
        await o.Ac().GonderSayfadan(cikis, "/Unsubscribe", ("t", cikis.Split("t=")[1]));
        Assert.NotNull(o.Db(d => d.Leads.Single(x => x.Id == firma).UnsubscribedAt));
        Assert.Contains("geçersiz", await o.Ac().Oku("/Unsubscribe?t=uydurma"));

        await t.GonderSayfadan("/Leads", "/Mail/Send", ("leadId", $"{firma}"), ("subject", "tekrar"), ("body", "x"));
        Assert.DoesNotContain(o.Mailler, x => x.Subject == "tekrar");
    }

    [Fact]
    public async Task Gitmeyen_mail_haktan_dusmez_hak_bitince_durur()
    {
        var (t, id, _) = await o.MusteriAsync();
        var firma = o.Firma(id);
        await t.Gonder("/MailSettings", [.. Smtp, ("MailPassword", "x")]);
        Task Gonder(string konu) => t.GonderSayfadan("/Mail", "/Mail/Send", ("leadId", $"{firma}"), ("subject", konu), ("body", "y"));

        o.MailHatasi = "sunucu yok";
        await Gonder("hatali");
        o.MailHatasi = null;
        Assert.Contains("sunucu yok", await t.Oku("/Mail"));
        Assert.Equal(0, o.Db(d => d.TenantUsages.Single(x => x.TenantId == id).MailCount));

        o.Sql($"UPDATE TenantUsages SET MailCount = 99 WHERE TenantId = {id}");
        await Gonder("sonhak");
        await Gonder("fazla");
        Assert.Contains("mail hakkınız doldu", await t.Oku("/Mail"));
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
        t.Gonder("/SmsSettings", ("ProviderName", saglayici), ("Username", "u"), ("Password", "p"), ("Header", "BASLIK"), ("IsActive", "true"));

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

        await t.GonderSayfadan("/Sms", "/Sms/SendBulk", ("targetGroup", "all"), ("message", "Kampanya"));
        Assert.Contains("2 SMS gönderildi", await t.Oku("/Sms"));
        Assert.Equal(["5321112233", "5411112233"], o.Ag.Istekler.Select(x => Regex.Match(x.Adres, "gsmno=(\\d+)").Groups[1].Value).Order());

        await t.GonderSayfadan("/Sms", "/Sms/SendBulk", ("targetGroup", "all"), ("message", "Kampanya"));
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
        await t.GonderSayfadan("/Sms", "/Sms/SendBulk", ("targetGroup", "all"), ("message", "M"));
        Assert.Contains("işlem durduruldu", await t.Oku("/Sms"));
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
        await t.GonderSayfadan("/Sms", "/Sms/Send", ("leadId", $"{firma}"), ("message", "Merhaba"));
        Assert.Equal(basarili, o.Db(d => d.SmsLogs.Single(x => x.LeadId == firma).IsSuccess));
        Assert.Contains(saglayici == "Verimor" ? "905321112233" : "5321112233", o.Ag.Istekler.Single().Govde);
    }

    [Fact]
    public async Task Sablon_gizlenir_eklenir_ve_sistem_sablonu_korunur()
    {
        var (t, id, _) = await o.MusteriAsync();
        var sistem = o.Db(d => d.MailTemplates.First(x => x.IsSystemTemplate));
        await t.GonderSayfadan("/MailTemplates", "/MailTemplates/HideSystemTemplate", ("id", $"{sistem.Id}"));
        Assert.DoesNotContain(sistem.TemplateName, await t.Oku("/Mail"));
        await t.GonderSayfadan("/MailTemplates", "/MailTemplates/Delete", ("id", $"{sistem.Id}"));
        await t.Gonder("/MailTemplates/Create", ("TemplateName", "Benim"), ("Subject", "K"), ("Body", "G"), ("IsSystemTemplate", "true"));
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
            var html = await t.Oku("/Leads?search=" + Uri.EscapeDataString(arama));
            Assert.Contains("IŞIK İnşaat", html);
            Assert.DoesNotContain("Başka Firma", html);
        }
        var y = await t.Al("/Leads/Export?search=istanbul");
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
        Assert.Contains("E-posta Bul (4)", await t.Oku("/Leads"));
        await t.GonderSayfadan("/Leads", "/Leads/FindEmails");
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
        var ilk = new Ortam();
        await ilk.YoneticiAsync();
        ilk.Sql($"INSERT INTO __EFMigrationsHistory VALUES ('29990101000000_Gelecek', '10.0.16')");
        using var ikinci = new Ortam { Klasor = ilk.Klasor };
        var y = await ikinci.Ac().Al("/saglik");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, y.StatusCode);
        Assert.Contains("daha yeni bir sürümüne ait", await y.Content.ReadAsStringAsync());
        ilk.Dispose();
    }

    [Fact]
    public async Task Varsayilan_sifreli_yonetici_kapatilir_ve_kurulum_istenir()
    {
        var ilk = new Ortam();
        await ilk.YoneticiAsync();
        ilk.Sql($"UPDATE AppUsers SET PasswordHash = {PasswordHelper.Hash("Admin123!")}");
        using var ikinci = new Ortam { Klasor = ilk.Klasor };
        Assert.Equal("/Account/Setup", (await ikinci.Ac().Al("/Account/Login")).Headers.Location?.OriginalString);
        Assert.Contains("kodu hatalı", WebUtility.HtmlDecode(await (await ikinci.Ac().Gonder("/Account/Setup", ("code", "YANLIS"), ("fullName", "a"), ("email", "a@b.co"), ("password", Ortam.Sifre))).Content.ReadAsStringAsync()));
        await (await ikinci.YoneticiAsync()).Oku("/SuperAdmin"); // aynı e-postayla yeniden açılır
        ilk.Dispose();
    }
}
