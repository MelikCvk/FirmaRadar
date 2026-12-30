namespace FirmaRadar.Helpers
{
    /// <summary>WhatsApp ve tek tek mail ekranlarındaki örnek mesajlar. Her konuda firmanın durumuna göre ayrı metin vardır.</summary>
    public static class WhatsAppMesajlari
    {
        /// <param name="Site">true: sitesi olan firmaya, false: olmayana önerilen ilk mesaj. null: cevap verene gönderilen ikinci mesaj.</param>
        /// <param name="Baslik">Tek tek mailde konu satırı.</param>
        /// <param name="Hatirlat">Cevap vermeyene bir kez giden kısa hatırlatma.</param>
        public record Durum(string Kod, string Ad, bool? Site, string Metin, string Baslik, bool Hatirlat = false);
        public record Konu(string Kod, string Ad, Durum[] Durumlar);

        private const string Son = "\n\nMüsaitseniz ve ilgilenirseniz, kısaca göstermek için size uygun bir gün ve saat rica ederim. İlgilenmezseniz hiç sorun değil, yazmanız yeterli.";
        private const string SiteAdresi = "https://cevikpos.com/web-cozumleri";
        private const string Tesekkur = "Çok teşekkür ederim. ", Zaman = " Size hangi gün ve saat uyar?";

        private static Durum Hatirlatma(string inceleme) => new("hatirlat", "Hatırlatma", null,
            "Merhaba, birkaç gün önce size yazmıştım, gözünüzden kaçmış olabilir diye bir kez hatırlatmak istedim." + inceleme + "\n\nİlgilenirseniz size uygun bir zamanda kısaca anlatırım. İlgilenmezseniz hiç sorun değil, yazmanız yeterli.",
            "{FirmaAdi} için kısa bir hatırlatma", true);

        // Yönetici kendi ürünlerini tanıtır; müşterinin ne sattığı bilinmediği için ona genel metin verilir
        public static Konu[] Konular(bool yonetici) => yonetici
            ?
            [
                Urun("qrmenu", "QR Menü ve web sitesi", "QR menü", "QR menüsü", "QR menünüzü", "QR menünüzü de", "Kafe ve restoranlara QR menü hazırlıyorum, yalnızca menü göstermiyor, siparişi de alıyor:", "web sitesi ve QR menü",
                    "- Misafir masadan sipariş verir, mutfak ekranına sesli düşer\n- Bar kendi ekranında yalnızca içecekleri görür\n- Garson; çağrıları, hesap isteyenleri ve hazır siparişleri tek ekranda görür\n- Fiyatı değiştirirsiniz, menüde anında görünür, baskı masrafı olmaz",
                    "Kurulum ve menü girişi ücretsiz, onu ben yapıyorum.",
                    "Örnek menü", "https://qrmenu.cevikpos.com/ornek-kafe",
                    "Örnek menüyü telefonunuzdan deneyebilirsiniz:\nhttps://qrmenu.cevikpos.com/ornek-kafe\n\nMutfak, bar ve garson ekranları elinizdeki telefon ya da tablette açılıyor, ek cihaz gerekmiyor. Menü 20 dilde, turist misafir kendi dilinde okuyor. Basılı menünüzün fotoğrafını atmanız yeterli, ürünleri ve fiyatları ücretsiz giriyorum.\n\nSizin menünüzle nasıl duracağını 10 dakikada göstereyim."),
                Urun("randevu", "Online randevu ve web sitesi", "online randevu", "online randevusu", "online randevu alabileceğim bir yer", "online randevu sayfanızı da", "İşletmelere online randevu sistemi kuruyorum, siz çalışırken randevuyu o alıyor:", "web sitesi ve online randevu sistemi",
                    "- Müşteri boş saati görür, gece bile randevusunu kendisi alır\n- WhatsApp'tan hatırlatma gider, unutulan randevu azalır\n- Aynı saate iki kişi yazılmaz, kasa ve gün sonu hazır gelir",
                    "14 gün ücretsiz deneyebilirsiniz, kart istemiyor.",
                    "Randevu sistemi", "https://rendy.com.tr",
                    "Randevu sistemimize buradan bakabilirsiniz:\nhttps://rendy.com.tr\n\nHatırlatmalar randevudan 1 gün ve 2 saat önce kendiliğinden gidiyor, isterseniz kapora da alabiliyorsunuz. 14 gün ücretsiz, kart istemiyor.\n\nSizin işletmenizde nasıl çalışacağını 10 dakikada göstereyim.")
            ]
            :
            [
                new("genel", "Genel",
                [
                    new("sitevar", "Sitesi var", true, "Merhaba, nasılsınız?\n\nWeb sitenizi inceledim. İşinize yarayabileceğini düşündüğüm bir ürünümüz var, kısaca anlatmak isterim." + Son, "{FirmaAdi} için kısa bir bilgi"),
                    new("siteyok", "Sitesi yok", false, "Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim. İşinize yarayabileceğini düşündüğüm bir ürünümüz var, kısaca anlatmak isterim." + Son, "{FirmaAdi} için kısa bir bilgi"),
                    new("cevap", "Cevap verene", null, Tesekkur + "Size özel nasıl olacağını 10 dakikada göstereyim." + Zaman, "{FirmaAdi} için görüşme"),
                    Hatirlatma("")
                ])
            ];

        private static Konu Urun(string kod, string ad, string kisa, string etiket, string goremedim, string ikisi, string isim, string birlikte, string kazanc, string teklif, string urunAdi, string urunAdresi, string tanitim) => new(kod, ad,
        [
            new("urunyok", $"Sitesi var, {etiket} yok", true,
                $"Merhaba, nasılsınız?\n\nWeb sitenizi incelerken {goremedim} göremedim. {isim}\n\n{kazanc}\n\n{teklif}\n\nİncelemek isterseniz: {urunAdresi}" + Son, $"{{FirmaAdi}} için {kisa}"),
            new("ikisiyok", "İkisi de yok", false,
                $"Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim ama web sitenizi de {ikisi} bulamadım. İşletmelere {birlikte} hazırlıyorum:\n\n{kazanc}\n- Web siteniz adresinizi, telefonunuzu ve işinizi tek yerde gösterir\n\n{teklif.Replace("Kurulum ve", "QR menüde kurulum ve").Replace("14 gün", "Randevu sistemini 14 gün")}\n\nİncelemek isterseniz:\n{urunAdi}: {urunAdresi}\nWeb sitesi: {SiteAdresi}" + Son, $"{{FirmaAdi}} için web sitesi ve {kisa}"),
            new("siteyok", "Yalnızca sitesi yok", false,
                "Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim ama web sitenizi bulamadım. İşletmelere web sitesi hazırlıyorum:\n\n- Telefonda hızlı açılır, işinizi ve iletişim bilgilerinizi tek yerde gösterir\n- Metin ve görselleri kod bilmeden kendiniz değiştirirsiniz\n- Alan adı, kurumsal e-posta ve bakım gerekirse onunla da ben ilgilenirim\n\nİlk görüşme ve teklif ücretsiz.\n\nİncelemek isterseniz: " + SiteAdresi + Son, "{FirmaAdi} için web sitesi"),
            new("cevapurun", $"Cevap verene: {kisa}", null, Tesekkur + tanitim + Zaman, $"{{FirmaAdi}} için {kisa}"),
            new("cevapsite", "Cevap verene: web sitesi", null,
                Tesekkur + "Yaptığım işlere buradan bakabilirsiniz:\n" + SiteAdresi + "\n\nİçerikler hazırsa site genellikle 1-2 haftada yayına alınıyor, teklif ücretsiz.\n\nSizin için nasıl bir site olabileceğini 10 dakikada anlatayım." + Zaman, "{FirmaAdi} için web sitesi"),
            Hatirlatma($"\n\nİncelemek isterseniz: {urunAdresi}")
        ]);
    }
}
