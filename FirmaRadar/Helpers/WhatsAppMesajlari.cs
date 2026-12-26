namespace FirmaRadar.Helpers
{
    /// <summary>WhatsApp ve tek tek mail ekranlarındaki örnek mesajlar. Her konuda firmanın durumuna göre ayrı metin vardır.</summary>
    public static class WhatsAppMesajlari
    {
        /// <param name="Site">true: sitesi olan firmaya, false: olmayana önerilen ilk mesaj. null: cevap verene gönderilen ikinci mesaj.</param>
        /// <param name="Baslik">Tek tek mailde konu satırı.</param>
        public record Durum(string Kod, string Ad, bool? Site, string Metin, string Baslik);
        public record Konu(string Kod, string Ad, Durum[] Durumlar);

        private const string Son = "\n\nMüsaitseniz ve ilgilenirseniz, kısaca göstermek için size uygun bir gün ve saat rica ederim. İlgilenmezseniz hiç sorun değil, yazmanız yeterli.";
        private const string SiteAdresi = "https://cevikpos.com/web-cozumleri";
        private const string Tesekkur = "Çok teşekkür ederim. ", Zaman = " Size hangi gün ve saat uyar?";

        // Yönetici kendi ürünlerini tanıtır; müşterinin ne sattığı bilinmediği için ona genel metin verilir
        public static Konu[] Konular(bool yonetici) => yonetici
            ?
            [
                Urun("qrmenu", "QR Menü ve web sitesi", "QR menü", "QR menüsü", "QR menünüzü", "QR menünüzü de", "Kafe ve restoranlara QR menü hazırlıyorum, fiyat değişince yeniden bastırmak gerekmiyor.", "web sitesi ve QR menü",
                    "Örnek menü", "https://qrmenu.cevikpos.com/ornek-kafe", "Örnek menüye buradan bakabilirsiniz:\nhttps://qrmenu.cevikpos.com/ornek-kafe\n\nSizin menünüzle nasıl duracağını 10 dakikada göstereyim."),
                Urun("randevu", "Online randevu ve web sitesi", "online randevu", "online randevusu", "online randevu alabileceğim bir yer", "online randevu sayfanızı da", "İşletmelere online randevu sistemi kuruyorum, müşteriniz boş saati görüp randevusunu kendisi alıyor.", "web sitesi ve online randevu sistemi",
                    "Randevu sistemi", "https://rendy.com.tr", "Randevu sistemimize buradan bakabilirsiniz:\nhttps://rendy.com.tr\n\nSizin işletmenizde nasıl çalışacağını 10 dakikada göstereyim.")
            ]
            :
            [
                new("genel", "Genel",
                [
                    new("sitevar", "Sitesi var", true, "Merhaba, nasılsınız?\n\nWeb sitenizi inceledim. İşinize yarayabileceğini düşündüğüm bir ürünümüz var, kısaca anlatmak isterim." + Son, "{FirmaAdi} için kısa bir bilgi"),
                    new("siteyok", "Sitesi yok", false, "Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim. İşinize yarayabileceğini düşündüğüm bir ürünümüz var, kısaca anlatmak isterim." + Son, "{FirmaAdi} için kısa bir bilgi"),
                    new("cevap", "Cevap verene", null, Tesekkur + "Size özel nasıl olacağını 10 dakikada göstereyim." + Zaman, "{FirmaAdi} için görüşme")
                ])
            ];

        private static Konu Urun(string kod, string ad, string kisa, string etiket, string goremedim, string ikisi, string isim, string birlikte, string urunAdi, string urunAdresi, string tanitim) => new(kod, ad,
        [
            new("urunyok", $"Sitesi var, {etiket} yok", true,
                $"Merhaba, nasılsınız?\n\nWeb sitenizi incelerken {goremedim} göremedim. Ben bu işle uğraşıyorum. {isim}\n\nİncelemek isterseniz: {urunAdresi}" + Son, $"{{FirmaAdi}} için {kisa}"),
            new("ikisiyok", "İkisi de yok", false,
                $"Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim ama web sitenizi de {ikisi} bulamadım. Ben bu işle uğraşıyorum, işletmelere {birlikte} hazırlıyorum.\n\nİncelemek isterseniz:\n{urunAdi}: {urunAdresi}\nWeb sitesi: {SiteAdresi}" + Son, $"{{FirmaAdi}} için web sitesi ve {kisa}"),
            new("siteyok", "Yalnızca sitesi yok", false,
                "Merhaba, nasılsınız?\n\nİnternette işletmenize denk geldim ama web sitenizi bulamadım. Ben bu işle uğraşıyorum, işletmelere web sitesi hazırlıyorum.\n\nİncelemek isterseniz: " + SiteAdresi + Son, "{FirmaAdi} için web sitesi"),
            new("cevapurun", $"Cevap verene: {kisa}", null, Tesekkur + tanitim + Zaman, $"{{FirmaAdi}} için {kisa}"),
            new("cevapsite", "Cevap verene: web sitesi", null,
                Tesekkur + "Yaptığım işlere buradan bakabilirsiniz:\n" + SiteAdresi + "\n\nSizin için nasıl bir site olabileceğini 10 dakikada anlatayım." + Zaman, "{FirmaAdi} için web sitesi")
        ]);
    }
}
