using System.Net;
using FirmaRadar.Models;

namespace FirmaRadar.Testler;

/// <summary>Bugün ekranı, takip günü, seçilenleri gönderim ekranına taşıma ve sade menü.</summary>
public class TakipTestleri
{
    private static Lead Bul(Ortam o, int id) => o.Db(d => d.Leads.Single(x => x.Id == id));
    private static void Yaz(Ortam o, int id, Action<Lead> f) => o.Db(d => { f(d.Leads.Single(x => x.Id == id)); return d.SaveChanges(); });
    private static async Task<string> Bugun(Tarayici t) => WebUtility.HtmlDecode(await t.Oku("/panel")).Split("id=\"bugun\"")[1].Split("</section>")[0];

    [Fact]
    public async Task Yazilan_firma_uc_gun_sonra_bir_kez_hatirlatmaya_duser()
    {
        await using var o = new Ortam();
        var (t, id, _) = await o.MusteriAsync();
        var a = o.Firma(id, "Hatırlat Kafe", eposta: null);
        Task Isaret(string sonuc) => t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", sonuc));

        Assert.Contains("WhatsApp'tan yaz (1)", await Bugun(t));
        await Isaret("gonderildi");
        Assert.Equal(DateTime.Today.AddDays(3), Bul(o, a).FollowUpAt);
        Assert.DoesNotContain("Hatırlat Kafe", await Bugun(t));

        // Günü gelmeden ikinci kez yazmak hatırlatmayı silmez
        await Isaret("gonderildi");
        Assert.Equal(DateTime.Today.AddDays(3), Bul(o, a).FollowUpAt);

        Yaz(o, a, x => x.FollowUpAt = DateTime.Today.AddDays(-2));
        var panel = await Bugun(t);
        Assert.Contains("Hatırlat Kafe", panel);
        Assert.Contains("2 gün gecikti", panel);
        Assert.Contains($"/whatsapp?tur=hatirlatma&firmalar={a}", panel);

        // Hatırlatma yazılınca bir daha düşmez
        await Isaret("gonderildi");
        Assert.Null(Bul(o, a).FollowUpAt);
        Assert.DoesNotContain("Hatırlat Kafe", await Bugun(t));

        // İleti istemeyen ve cevap veren listede olmaz
        Yaz(o, a, x => { x.FollowUpAt = DateTime.Today; x.UnsubscribedAt = DateTime.Now; });
        Assert.DoesNotContain("Hatırlat Kafe", await Bugun(t));
        Yaz(o, a, x => x.UnsubscribedAt = null);
        Assert.Contains("Hatırlat Kafe", await Bugun(t));
        await Isaret("cevap");
        Assert.Equal(("Görüşüldü", null), (Bul(o, a).Status, Bul(o, a).FollowUpAt));

        // Sıraya geri alınan firma yeni sayılır
        Yaz(o, a, x => (x.Status, x.FollowUpAt) = ("WhatsApp Yazıldı", DateTime.Today));
        await Isaret("geri");
        Assert.Equal(("Yeni", null), (Bul(o, a).Status, Bul(o, a).FollowUpAt));
    }

    [Fact]
    public async Task Gorusme_sonucu_tek_dokunusla_islenir()
    {
        await using var o = new Ortam();
        var (t, id, _) = await o.MusteriAsync();
        var (baska, _, _) = await o.MusteriAsync();
        var a = o.Firma(id, "Ara Berber");
        Yaz(o, a, x => (x.Status, x.Notes) = ("Aranacak", "Eski not"));
        Task<HttpResponseMessage> Isle(string sonuc, params (string, string)[] ek) => t.GonderSayfadan("/firmalar/ekle", $"/firmalar/takip/{a}", [("sonuc", sonuc), .. ek]);
        var yarin = DateTime.Today.AddDays(1);

        Assert.Contains("Ara Berber", await Bugun(t)); // günü olmayan "Aranacak" da listede
        Assert.Equal("/panel", (await Isle("acmadi", ("donus", "panel"))).Headers.Location?.OriginalString);
        Assert.Equal(("Aranacak", yarin), (Bul(o, a).Status, Bul(o, a).FollowUpAt));
        Assert.StartsWith("Eski not\n", Bul(o, a).Notes);
        Assert.Contains("Arandı, açmadı.", Bul(o, a).Notes);
        Assert.DoesNotContain("Ara Berber", await Bugun(t));

        Assert.Equal($"/firmalar/detay/{a}", (await Isle("teklif")).Headers.Location?.OriginalString);
        Assert.Equal(("Görüşüldü", yarin), (Bul(o, a).Status, Bul(o, a).FollowUpAt));
        Assert.Contains("Sonraki adım", WebUtility.HtmlDecode(await t.Oku($"/firmalar/detay/{a}")));

        // Teklif verilmiş firma aranmayınca durumu geri düşmez, günü gelince listeye girer
        Yaz(o, a, x => x.Status = "Teklif Gönderildi");
        await Isle("tarih", ("tarih", $"{DateTime.Today:yyyy-MM-dd}"));
        Assert.Equal(("Teklif Gönderildi", DateTime.Today), (Bul(o, a).Status, Bul(o, a).FollowUpAt));
        Assert.Contains("Ara Berber", await Bugun(t));

        // Geçmiş, boş ve bozuk gün işlenmez
        foreach (var gun in new[] { $"{DateTime.Today.AddDays(-1):yyyy-MM-dd}", "", "abc" }) await Isle("tarih", ("tarih", gun));
        Assert.Equal(DateTime.Today, Bul(o, a).FollowUpAt);
        Assert.Equal(HttpStatusCode.BadRequest, (await Isle("uydurma")).StatusCode);

        // Başkasının firmasına dokunulamaz
        Assert.Equal("/firmalar", (await baska.GonderSayfadan("/firmalar/ekle", $"/firmalar/takip/{a}", ("sonuc", "ilgilenmedi"))).Headers.Location?.OriginalString);
        Assert.Equal("Teklif Gönderildi", Bul(o, a).Status);
        Assert.DoesNotContain("Ara Berber", await Bugun(baska));

        await Isle("ilgilenmedi");
        Assert.Equal(("İlgilenmedi", null), (Bul(o, a).Status, Bul(o, a).FollowUpAt));
        Assert.DoesNotContain("Ara Berber", await Bugun(t));
    }

    [Fact]
    public async Task Secilen_firmalar_gonderim_ekranina_tasinir()
    {
        await using var o = new Ortam();
        var (t, id, _) = await o.MusteriAsync();
        var (_, baskaId, _) = await o.MusteriAsync();
        var a = o.Firma(id, "Seçili Bir", "0532 111 22 01", "bir@ornek.com");
        var b = o.Firma(id, "Seçili İki", "0532 111 22 02", null);
        o.Firma(id, "Seçilmeyen", "0532 111 22 03", "uc@ornek.com");
        var yabanci = o.Firma(baskaId, "Yabancı Firma", "0532 111 22 04", "dort@ornek.com");
        async Task<string> Liste(string yol, string gecmis) => WebUtility.HtmlDecode(await t.Oku(yol)).Split(gecmis)[0].Split("Sıradaki firmalar")[1];

        var mail = await Liste($"/tek-mail?firmalar={a},{b},{yabanci},x,,-3", "Son yazılanlar");
        Assert.Contains("Seçili Bir", mail);
        Assert.Contains("checked", mail);
        Assert.Contains("Seçtiğiniz 3 firmadan 1 tanesi burada", mail);
        foreach (var yok in new[] { "Seçili İki", "Seçilmeyen", "Yabancı Firma" }) Assert.DoesNotContain(yok, mail);

        var wa = await Liste($"/whatsapp?firmalar={a},{b}", "Son yazılanlar");
        Assert.Contains("Seçili Bir", wa); // e-postası olsa da seçildiği için gelir
        Assert.Contains("Seçili İki", wa);
        Assert.DoesNotContain("Seçilmeyen", wa);

        // Bugün yazılmış firma listede görünür ama işaretli gelmez
        await t.GonderSayfadan("/whatsapp", "/whatsapp/sonuc", ("id", $"{a}"), ("sonuc", "gonderildi"));
        Assert.DoesNotContain("checked", (await Liste($"/whatsapp?firmalar={a}", "Son yazılanlar")));

        // Seçim yokken ekranlar eskisi gibi
        Assert.DoesNotContain("Seçtiğiniz", await t.Oku("/tek-mail"));
        Assert.DoesNotContain("data-sec checked", await t.Oku("/tek-mail"));
    }

    [Fact]
    public async Task Menu_sade_ama_her_ekrana_ulasilir()
    {
        await using var o = new Ortam();
        var (t, _, _) = await o.MusteriAsync();
        var gonder = await t.Oku("/tek-mail");
        foreach (var yol in new[] { "/tek-mail", "/whatsapp", "/mail", "/sms", "/gonderimler" })
        {
            Assert.Contains($"href=\"{yol}\"", gonder);
            Assert.Contains("fr-ust-sekme", await t.Oku(yol));
        }
        Assert.Contains("href=\"/sms-sablonlari\"", await t.Oku("/mail-sablonlari"));
        Assert.Contains("href=\"/firmalar/ekle\"", await t.Oku("/firmalar"));
        Assert.DoesNotContain("fr-ust-sekme", await t.Oku("/panel"));
    }
}
