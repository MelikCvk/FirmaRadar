namespace FirmaRadar.Helpers
{
    /// <summary>
    /// Sitenin adresleri. Bağlantılar bu listeden üretilir; eski adresler (/SuperAdmin gibi) buradaki yenisine yönlenir.
    /// Yeni bir ekran eklendiğinde buraya da satırı eklenir.
    /// </summary>
    public static class Adresler
    {
        private static readonly (string Adres, string Hedef)[] Liste =
        [
            ("iletisim", "Landing/Contact"),
            ("konu/{id}", "Landing/Topic"),
            ("firma-listesi", "Landing/Lists"),
            ("firma-listesi/{id}", "Landing/List"),
            ("demo-iste", "Landing/Demo"),
            ("giris", "Account/Login"),
            ("kayit", "Account/Register"),
            ("giris/google", "Google/Start"),
            ("giris/google/donus", "Google/Callback"),
            ("giris/google/bagla", "Google/Link"),
            ("kayit/google", "Google/Register"),
            ("cikis", "Account/Logout"),
            ("kurulum", "Account/Setup"),
            ("sifremi-unuttum", "Account/Forgot"),
            ("sifre-yenile", "Account/Reset"),
            ("sifre-degistir", "Account/Password"),
            ("sure-doldu", "Account/Expired"),

            ("panel", "Home/Index"),
            ("gizlilik", "Home/Privacy"),
            ("kullanim-sartlari", "Home/Terms"),
            ("satis-ve-iade", "Home/Sales"),

            ("firmalar", "Leads/Index"),
            ("firmalar/ekle", "Leads/Create"),
            ("firmalar/detay/{id?}", "Leads/Details"),
            ("firmalar/duzenle/{id?}", "Leads/Edit"),
            ("firmalar/sil/{id?}", "Leads/Delete"),
            ("firmalar/ileti-durdur/{id?}", "Leads/Unsubscribe"),
            ("firmalar/takip/{id?}", "Leads/FollowUp"),
            ("firmalar/alan", "Leads/Area"),
            ("firmalar/eposta-bul", "Leads/FindEmails"),
            ("firmalar/cop-kutusu", "Leads/Trash"),
            ("firmalar/geri-al/{id?}", "Leads/Restore"),
            ("firmalar/kalici-sil/{id?}", "Leads/Purge"),
            ("firmalar/excel", "Leads/Export"),
            ("firma-ara", "Search/Index"),
            ("firma-ara/kaydet", "Search/SaveSelected"),

            ("mail", "Mail/Index"),
            ("mail/gonder", "Mail/Send"),
            ("tek-mail", "TekMail/Index"),
            ("tek-mail/gonder", "TekMail/Send"),
            ("tek-mail/sonuc", "TekMail/Result"),
            ("sms", "Sms/Index"),
            ("sms/gonder", "Sms/Send"),
            ("whatsapp", "WhatsApp/Index"),
            ("whatsapp/sonuc", "WhatsApp/Result"),
            ("gonderimler", "Bulk/Index"),
            ("gonderimler/baslat", "Bulk/Create"),
            ("gonderimler/detay/{id?}", "Bulk/Details"),
            ("gonderimler/iptal/{id?}", "Bulk/Cancel"),
            ("mail-sablonlari", "MailTemplates/Index"),
            ("mail-sablonlari/ekle", "MailTemplates/Create"),
            ("mail-sablonlari/onizle", "MailTemplates/Preview"),
            ("mail-sablonlari/deneme/{id?}", "MailTemplates/Test"),
            ("mail-sablonlari/iletim-testi", "MailTemplates/DeliveryTest"),
            ("mail-sablonlari/geri-donenler", "MailTemplates/Bounces"),
            ("mail-sablonlari/kopyala/{id?}", "MailTemplates/Copy"),
            ("mail-sablonlari/mailden", "MailTemplates/CreateFromMail"),
            ("mail-sablonlari/duzenle/{id?}", "MailTemplates/Edit"),
            ("mail-sablonlari/sil/{id?}", "MailTemplates/Delete"),
            ("mail-sablonlari/gizle/{id?}", "MailTemplates/HideSystemTemplate"),
            ("mail-sablonlari/goster/{id?}", "MailTemplates/ShowSystemTemplate"),
            ("sms-sablonlari", "SmsTemplates/Index"),
            ("sms-sablonlari/ekle", "SmsTemplates/Create"),
            ("sms-sablonlari/sil/{id?}", "SmsTemplates/Delete"),

            ("paketim", "Billing/Index"),
            ("paketim/ode", "Billing/Start"),
            ("paketim/havale", "Billing/Transfer"),
            ("paketim/havale/{id}", "Billing/TransferOrder"),
            ("paketim/havale-bildir/{id?}", "Billing/TransferDone"),
            ("odeme/sonuc", "Billing/Result"),
            ("odeme/bildirim", "Billing/Callback"),

            ("ayarlar", "Settings/Index"),
            ("ayarlar/mail", "MailSettings/Index"),
            ("ayarlar/sms", "SmsSettings/Index"),

            ("yonetim", "SuperAdmin/Index"),
            ("yonetim/musteri/{id?}", "SuperAdmin/UpdateTenant"),
            ("yonetim/musteri-durum/{id?}", "SuperAdmin/ToggleTenant"),
            ("yonetim/kullanici", "SuperAdmin/UpdateUser"),
            ("yonetim/paket/{id?}", "SuperAdmin/UpdatePlan"),
            ("yonetim/sifre-sifirla", "SuperAdmin/ResetPassword"),
            ("yonetim/havale-onay/{id?}", "SuperAdmin/ApproveTransfer"),
            ("yonetim/havale-kapat/{id?}", "SuperAdmin/RejectTransfer"),
            ("yonetim/marka", "SuperAdmin/Brand"),
            ("yonetim/marka/varsayilan", "SuperAdmin/ResetBrand"),
            ("yonetim/marka/guncelleme-ekrani", "SuperAdmin/UpdatePreview"),
            ("yonetim/icerik", "SuperAdmin/ContentPage"),
            ("yonetim/ayarlar", "SuperAdmin/Settings"),
            ("yonetim/deneme-maili", "SuperAdmin/TestMail"),
            ("yonetim/kampanya", "SuperAdmin/Kampanya"),
            ("yonetim/kampanya/kod-ekle", "SuperAdmin/KuponEkle"),
            ("yonetim/kampanya/kod-durum/{id?}", "SuperAdmin/KuponDurum"),
            ("yonetim/kampanya/kaydet", "SuperAdmin/KampanyaKaydet"),
            ("yonetim/talepler", "SuperAdmin/Demos"),
            ("yonetim/talepler/tamam/{id?}", "SuperAdmin/DemoHandled"),
            ("yonetim/kayitlar", "SuperAdmin/Logs"),
            ("yonetim/sektorler", "SectorOptions/Index"),
            ("yonetim/sektorler/ekle", "SectorOptions/Create"),
            ("yonetim/sektorler/duzenle/{id?}", "SectorOptions/Edit"),
            ("yonetim/sektorler/durum/{id?}", "SectorOptions/ToggleActive"),
            ("yonetim/sektorler/sil/{id?}", "SectorOptions/Delete"),

            ("ileti-iptal", "Unsubscribe/Index")
        ];

        /// <summary>Elle yazılınca akla gelen başka yazımlar.</summary>
        private static readonly Dictionary<string, string> Yakin = new(StringComparer.OrdinalIgnoreCase)
        {
            ["/yönetim"] = "/yonetim",
            ["/admin"] = "/yonetim",
            ["/giriş"] = "/giris",
            ["/login"] = "/giris",
            ["/kayıt"] = "/kayit",
            ["/çıkış"] = "/cikis"
        };

        private static readonly Dictionary<string, string> Eski = Liste.ToDictionary(x => x.Hedef, x => "/" + x.Adres, StringComparer.OrdinalIgnoreCase);

        public static void MapAdresler(this IEndpointRouteBuilder uygulama)
        {
            uygulama.MapControllerRoute("tanitim", "", new { controller = "Landing", action = "Index" });

            foreach (var (adres, hedef) in Liste)
            {
                var h = hedef.Split('/');
                uygulama.MapControllerRoute(hedef, adres, new { controller = h[0], action = h[1] });
            }

            // Hata sayfası ve eski adrese gönderilen formlar (açık kalmış sayfalar, önceki PayTR bildirimi)
            uygulama.MapControllerRoute("default", "{controller}/{action=Index}/{id?}");
        }

        /// <summary>Eski ya da yakın yazılmış adresin güncel karşılığı; adres zaten güncelse null.</summary>
        public static string? Yenisi(PathString yol)
        {
            var p = yol.Value?.TrimEnd('/') ?? "";
            if (Yakin.TryGetValue(p, out var yakin)) return yakin;

            var parca = p.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parca.Length is 0 or > 3) return null;
            if (!Eski.TryGetValue($"{parca[0]}/{(parca.Length > 1 ? parca[1] : "Index")}", out var yeni)) return null;

            var kimlik = parca.Length > 2 ? "/" + Uri.EscapeDataString(parca[2]) : "";
            yeni = yeni.Replace("/{id?}", "") + kimlik;
            return yeni.Equals(p, StringComparison.OrdinalIgnoreCase) ? null : yeni;
        }
    }
}
