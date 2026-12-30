using System.Net;
using FirmaRadar.Models;
using FirmaRadar.Services;

namespace FirmaRadar.Testler;

public class KampanyaTestleri
{
    private static Task Ayarla(Tarayici y, params (string, string)[] a) => y.GonderSayfadan("/yonetim/ayarlar", "/yonetim/ayarlar", a);

    [Fact]
    public void Indirim_fiyatin_yuzde_90_ini_asmaz_en_az_1_tl_kalir()
    {
        Assert.Equal(149.85m, new IndirimKuponu { Tur = IndirimKuponu.Yuzde, Deger = 15 }.IndirimTutari(999));
        Assert.Equal(899.1m, new IndirimKuponu { Tur = IndirimKuponu.Tutar, Deger = 5000 }.IndirimTutari(999));
        Assert.Equal("YENI15", KuponServisi.Temizle(" yeni 15 "));
    }

    [Fact]
    public async Task Yonetim_kod_ekler_musteri_havalede_indirimli_oder_kod_bir_kez_kullanilir()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        var (t, id, _) = await o.MusteriAsync();
        o.Sql($"UPDATE TenantSubscriptions SET EndsAt = {DateTime.Now.AddDays(-1)} WHERE TenantId = {id}");
        await Ayarla(y, ("KayitAcik", "1"), ("HavaleAlici", "Deneme"), ("HavaleIban", "TR33 0006 1005 1978 6457 8413 26"));

        // Müşteri yönetime giremez
        Assert.NotEqual(HttpStatusCode.OK, (await t.Al("/yonetim/kampanya")).StatusCode);

        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-ekle", ("kod", "x"), ("tur", "yuzde"), ("deger", "10"));
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-ekle", ("kod", "fazla"), ("tur", "yuzde"), ("deger", "95"));
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-ekle", ("kod", "yeni15"), ("tur", "yuzde"), ("deger", "15"), ("sinir", "1"));
        Assert.Equal("YENI15", o.Db(d => d.IndirimKuponlari.Single().Kod));
        Assert.Contains("YENI15", await y.Oku("/yonetim/kampanya"));

        var pro = o.Db(d => d.SubscriptionPlans.Single(x => x.PlanName == "Pro"));
        var paketim = await t.Oku("/paketim?kupon=yeni15");
        Assert.Contains("uygulandı", paketim);
        Assert.Contains("name=\"kupon\" value=\"YENI15\"", paketim);
        Assert.Contains("geçerli değil", await t.Oku("/paketim?kupon=YOK1"));

        for (var i = 0; i < 2; i++)
            await t.GonderSayfadan("/paketim", "/paketim/havale", ("planId", $"{pro.Id}"), ("terms", "true"), ("kupon", "YENI15"));
        var s = o.Db(d => d.PaymentOrders.Single());
        Assert.Equal("YENI15", s.Coupon);
        var indirim = Math.Round(pro.MonthlyPrice * 0.15m, 2);
        Assert.Equal(indirim, s.Discount);
        Assert.Equal(Math.Round(pro.MonthlyPrice, 2) - indirim, s.Amount);
        Assert.Contains("indirim uygulandı", await t.Oku("/paketim/havale/" + s.OrderNo));
        Assert.Contains("YENI15 indirimi", await y.Oku("/yonetim"));

        // Sınır 1: başka müşteri kullanamaz
        var (baska, bid, _) = await o.MusteriAsync();
        o.Sql($"UPDATE TenantSubscriptions SET EndsAt = {DateTime.Now.AddDays(-1)} WHERE TenantId = {bid}");
        await baska.GonderSayfadan("/paketim", "/paketim/havale", ("planId", $"{pro.Id}"), ("terms", "true"), ("kupon", "YENI15"));
        Assert.Equal(1, o.Db(d => d.PaymentOrders.Count()));

        // Onaylanınca aynı müşteri aynı kodu tekrar kullanamaz
        await y.GonderSayfadan("/yonetim", "/yonetim/havale-onay", ("id", $"{s.Id}"));
        Assert.DoesNotContain("uygulandı", await t.Oku("/paketim?kupon=YENI15"));

        // Durdurulan kod geçersiz
        var kid = o.Db(d => d.IndirimKuponlari.Single().Id);
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-durum", ("id", $"{kid}"), ("aktif", "false"));
        Assert.False(o.Db(d => d.IndirimKuponlari.Single().Aktif));
    }

    [Fact]
    public async Task Kampanya_gecerli_kodla_sitede_ve_yeni_musterinin_panelinde_gorunur()
    {
        await using var o = new Ortam();
        var y = await o.YoneticiAsync();
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kaydet", ("acik", "true"), ("bicim", "pencere"), ("baslik", "Kış indirimi"), ("kod", "YOK"));
        Assert.Contains("geçerli bir indirim kodu", await y.Oku("/yonetim/kampanya"));

        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-ekle", ("kod", "KIS20"), ("tur", "yuzde"), ("deger", "20"));
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kaydet", ("acik", "true"), ("bicim", "pencere"), ("bicim", "serit"), ("yer", "ikisi"),
            ("baslik", "Kış indirimi"), ("metin", "Kodu kopyalayın"), ("kod", "kis20"), ("dugme", "Deneyin"), ("adres", "/kayit"));
        Assert.Contains("Yayında:", await y.Oku("/yonetim/kampanya"));

        var site = await o.Ac().Oku("/");
        Assert.Contains("data-kmp", site);
        Assert.Contains("KIS20", site);

        var (t, _, _) = await o.MusteriAsync();
        Assert.Contains("/paketim?kupon=KIS20", await t.Oku("/panel"));

        var kid = o.Db(d => d.IndirimKuponlari.Single().Id);
        await y.GonderSayfadan("/yonetim/kampanya", "/yonetim/kampanya/kod-durum", ("id", $"{kid}"), ("aktif", "false"));
        Assert.DoesNotContain("data-kmp", await o.Ac().Oku("/"));
        Assert.Contains("Yayında değil", await y.Oku("/yonetim/kampanya"));
    }
}
