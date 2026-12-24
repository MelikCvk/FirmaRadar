using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    /// <summary>ÇevikPOS ürünlerinin tanıtım mailleri. Yalnızca yönetici görür; istediği müşteri hesabına kopyalar. Metinler panelden değişir.</summary>
    public static class ProductMailTemplates
    {
        public const string SeedKey = "MailTasarimi", ImageKey = "MailGorseli", WhatsAppKey = "MailWhatsApp";
        public const string WhatsAppLine = "WhatsApp'tan yazın: {WhatsApp}\n\n";

        /// <summary>Bütün müşterilerin kullanabileceği ürünsüz tasarım.</summary>
        public static MailTemplate General() => new()
        {
            TemplateName = "Tasarımlı Tanıtım", IsSystemTemplate = true, IsDesigned = true, Color = "#1F3A5F",
            Subject = "{FirmaAdi} için kısa bir tanıtım",
            Heading = "İşinizi kolaylaştıracak bir önerimiz var",
            Body = "Merhaba {FirmaAdi},\n\nSize ürün ve hizmetlerimizi kısaca tanıtmak istiyoruz.\n\n- Birinci avantajınızı yazın\n- İkinci avantajınızı yazın\n- Üçüncü avantajınızı yazın\n\nİlginizi çekerse bu maile yanıt vermeniz yeterli.\n\nİyi çalışmalar."
        };

        public static MailTemplate[] All() =>
        [
            Product("QR Menü", "qrmenu", "#B4400D", "https://qrmenu.cevikpos.com", "QR Menü'yü incele",
                "{FirmaAdi} menüsü telefonda açılsın", "Fiyat değişince menü yeniden basılmasın",
                "Misafiriniz masadaki QR kodu okutur, menünüz telefonunda açılır. Fiyatı ya da ürünü değiştirdiğiniz an masalarda da değişir.",
                ["Fotoğraflı, kategorili menü", "Fiyatları anında güncelleme", "Uygulama indirmeden açılır"], "/mail/qrmenu-ekran.jpg"),
            Product("Online Davetiye", "davetiye", "#7A5A2B", "https://onlinedavetiye.cevikpos.com", "Örnekleri gör",
                "{FirmaAdi} müşterilerine dijital davetiye", "Davetiye tek bağlantı, yanıtlar tek ekranda",
                "Düğün, nişan ve özel günler için şık bir davetiye sayfası hazırlanır, WhatsApp'tan paylaşılır. Kimin geleceği tek ekranda toplanır.",
                ["Kişiye özel tasarım ve fotoğraf", "Konum, tarih ve geri sayım", "Katılım (LCV) takibi"], "/mail/davetiye-ekran.jpg"),
            Product("İadeGo", "iadego", "#047857", "https://iadego.cevikpos.com", "İadeGo'yu incele",
                "{FirmaAdi} için iade takibi", "Tedarikçide unutulan alacak kalmasın",
                "Tedarikçiye dönecek ürünleri saniyeler içinde kaydedin, firma firma takip edin, teslim tutanağıyla kapatın.",
                ["10 saniyede iade kaydı", "Firma firma alacak takibi", "Teslim tutanağı ve Excel rapor"], "/mail/iadego-ekran.jpg"),
            // Henüz satışta değil: satış değil, haber verme maili. Çıkınca metni panelden değiştirin.
            Product("ÇevikPOS", "cevikpos", "#3730A3", "https://cevikpos.com", "cevikpos.com'a git",
                "Yakında: {FirmaAdi} için hızlı kasa yazılımı", "Yakında: internet kesilse de süren satış",
                "ÇevikPOS'u hazırlıyoruz. Kasada hızlı satış, stok ve şube yönetimi tek yazılımda olacak. Bağlantı gelince veriler buluta aktarılacak.",
                ["Hızlı satış ekranı", "İnternetsiz çalışma, bulut eşitleme", "Çok şube, tek merkezden yönetim"],
                closing: "Çıktığında size haber vermemizi isterseniz bu maile yanıt verin."),
            Product("Rendy", "rendy", "#0F766E", "https://rendy.com.tr", "Rendy'yi incele",
                "{FirmaAdi} randevuları kendi kendine dolsun", "Telefona yetişemediğiniz randevu kaçmasın",
                "Müşteriniz boş saatleri görür, uygulama indirmeden randevusunu kendisi alır. Takvim, kasa ve personel tek panelde.",
                ["7/24 açık online randevu sayfası", "Randevu hatırlatmaları", "Kasa, müşteri ve personel yönetimi"], "/mail/rendy-ekran.jpg"),
            Product("FirmaRadar", "firmaradar", "#0F6E56", "https://firmaradar.cevikpos.com", "FirmaRadar'ı incele",
                "{FirmaAdi} için yeni müşteri listesi", "Yeni müşterin radarında",
                "Sektör ve ilçe seçin; firmalar telefonu, sitesi ve bulunabilen e-postasıyla listenize gelsin. Mail ve SMS'i aynı panelden gönderin.",
                ["Hazır sektörlerle firma arama", "Tek panelden mail ve SMS", "Satış takibi ve Excel'e aktarma"], "/mail/firmaradar-ekran.jpg")
        ];

        private static MailTemplate Product(string name, string code, string color, string url, string button, string subject, string heading, string text, string[] features, string? image = null,
            string closing = "Sorunuz olursa bu maile yanıt verin, size kısaca gösterelim.") => new()
        {
            TemplateName = name + " Tanıtımı", BrandName = name, IsDesigned = true, Color = color, LogoUrl = $"/mail/{code}.png", ImageUrl = image,
            ButtonText = button, ButtonUrl = url, Subject = subject, Heading = heading,
            Body = $"Merhaba {{FirmaAdi}},\n\n{text}\n\n- {string.Join("\n- ", features)}\n\n{WhatsAppLine}{closing}\n\nİyi çalışmalar,\nÇevikPOS"
        };
    }
}
