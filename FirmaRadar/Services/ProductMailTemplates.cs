using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    /// <summary>ÇevikPOS ürünlerinin tanıtım mailleri. Yalnızca yönetici görür; istediği müşteri hesabına kopyalar. Metinler panelden değişir.</summary>
    public static class ProductMailTemplates
    {
        public const string SeedKey = "MailTasarimi", ImageKey = "MailGorseli", WhatsAppKey = "MailWhatsApp", IntroKey = "MailSamimiGiris";
        public const string WhatsAppLine = "WhatsApp'tan yazın: {WhatsApp}\n\n";

        /// <summary>Bütün müşterilerin kullanabileceği ürünsüz tasarım.</summary>
        public static MailTemplate General() => new()
        {
            TemplateName = "Tasarımlı Tanıtım", IsSystemTemplate = true, IsDesigned = true, Color = "#1F3A5F",
            Subject = "{FirmaAdi} için kısa bir tanıtım",
            Heading = "İşinizi kolaylaştıracak bir önerimiz var",
            Body = "Merhaba {FirmaAdi},\n\nSize ürün ve hizmetlerimizi kısaca tanıtmak istiyoruz.\n\n- Birinci avantajınızı yazın\n- İkinci avantajınızı yazın\n- Üçüncü avantajınızı yazın\n\nİlginizi çekerse bu maile yanıt vermeniz yeterli.\n\nİyi çalışmalar."
        };

        public static MailTemplate[] All() => Build(previous: false);

        /// <summary>Samimi girişten önceki metinler: panelden değiştirilmemiş şablonu tanımak için.</summary>
        public static MailTemplate[] Previous() => Build(previous: true);

        private static MailTemplate[] Build(bool previous) =>
        [
            Product(previous, "QR Menü", "Ben Melik. Kafe ve restoranlara QR menü hazırlıyorum. {FirmaAdi} için de güzel olacağını düşündüm, o yüzden yazmak istedim.", "qrmenu", "#B4400D", "https://qrmenu.cevikpos.com", "QR Menü'yü incele",
                "{FirmaAdi} menüsü telefonda açılsın", "Fiyat değişince menü yeniden basılmasın",
                "Misafiriniz masadaki QR kodu okutur, menünüz telefonunda açılır. Fiyatı ya da ürünü değiştirdiğiniz an masalarda da değişir.",
                ["Fotoğraflı, kategorili menü", "Fiyatları anında güncelleme", "Uygulama indirmeden açılır"], "/mail/qrmenu-ekran.jpg"),
            Product(previous, "Online Davetiye", "Ben Melik. Düğün, nişan ve özel günler için online davetiye hazırlıyorum. {FirmaAdi} olarak siz de müşterilerinize sunmak isterseniz diye yazdım.", "davetiye", "#7A5A2B", "https://onlinedavetiye.cevikpos.com", "Örnekleri gör",
                "{FirmaAdi} müşterilerine dijital davetiye", "Davetiye tek bağlantı, yanıtlar tek ekranda",
                "Düğün, nişan ve özel günler için şık bir davetiye sayfası hazırlanır, WhatsApp'tan paylaşılır. Kimin geleceği tek ekranda toplanır.",
                ["Kişiye özel tasarım ve fotoğraf", "Konum, tarih ve geri sayım", "Katılım (LCV) takibi"], "/mail/davetiye-ekran.jpg"),
            Product(previous, "İadeGo", "Ben Melik. Tedarikçiye dönen ürünler defterde, mesajlarda kaybolup gidebiliyor. Bunun için küçük bir uygulama yaptım, {FirmaAdi} için de işe yarayabilir.", "iadego", "#047857", "https://iadego.cevikpos.com", "İadeGo'yu incele",
                "{FirmaAdi} için iade takibi", "Tedarikçide unutulan alacak kalmasın",
                "Tedarikçiye dönecek ürünleri saniyeler içinde kaydedin, firma firma takip edin, teslim tutanağıyla kapatın.",
                ["10 saniyede iade kaydı", "Firma firma alacak takibi", "Teslim tutanağı ve Excel rapor"], "/mail/iadego-ekran.jpg"),
            // Henüz satışta değil: satış değil, haber verme maili. Çıkınca metni panelden değiştirin.
            Product(previous, "ÇevikPOS", "Ben Melik. İşletmeler için yeni bir satış programı hazırlıyorum. Çıkmadan önce {FirmaAdi} gibi işletmelerin fikrini almak isterim.", "cevikpos", "#3730A3", "https://cevikpos.com", "cevikpos.com'a git",
                "Yakında: {FirmaAdi} için hızlı kasa yazılımı", "Yakında: internet kesilse de süren satış",
                (previous ? "ÇevikPOS'u hazırlıyoruz." : "Adı ÇevikPOS.") + " Kasada hızlı satış, stok ve şube yönetimi tek yazılımda olacak. Bağlantı gelince veriler buluta aktarılacak.",
                ["Hızlı satış ekranı", "İnternetsiz çalışma, bulut eşitleme", "Çok şube, tek merkezden yönetim"],
                closing: "Çıktığında size haber vermemizi isterseniz bu maile yanıt verin."),
            Product(previous, "Rendy", "Ben Melik. Randevuyla çalışan işletmeler için bir sistem geliştirdim. Müşteriyle ilgilenirken bir yandan telefona yetişmek zor, {FirmaAdi} için bu yükü biraz hafifletmek isterim.", "rendy", "#0F766E", "https://rendy.com.tr", "Rendy'yi incele",
                "{FirmaAdi} randevuları kendi kendine dolsun", "Telefona yetişemediğiniz randevu kaçmasın",
                "Müşteriniz boş saatleri görür, uygulama indirmeden randevusunu kendisi alır. Takvim, kasa ve personel tek panelde.",
                ["7/24 açık online randevu sayfası", "Randevu hatırlatmaları", "Kasa, müşteri ve personel yönetimi"], "/mail/rendy-ekran.jpg"),
            Product(previous, "FirmaRadar", "Ben Melik. Yeni müşteri aramak çok vakit alıyor, ben de bu işi kolaylaştıran bir program geliştirdim. {FirmaAdi} için de faydalı olur diye düşündüm.", "firmaradar", "#0F6E56", "https://firmaradar.cevikpos.com", "FirmaRadar'ı incele",
                "{FirmaAdi} için yeni müşteri listesi", "Yeni müşterin radarında",
                "Sektör ve ilçe seçin; firmalar telefonu, sitesi ve bulunabilen e-postasıyla listenize gelsin. Mail ve SMS'i aynı panelden gönderin.",
                ["Hazır sektörlerle firma arama", "Tek panelden mail ve SMS", "Satış takibi ve Excel'e aktarma"], "/mail/firmaradar-ekran.jpg")
        ];

        private static MailTemplate Product(bool previous, string name, string intro, string code, string color, string url, string button, string subject, string heading, string text, string[] features, string? image = null, string? closing = null) => new()
        {
            TemplateName = name + " Tanıtımı", BrandName = name, IsDesigned = true, Color = color, LogoUrl = $"/mail/{code}.png", ImageUrl = image,
            ButtonText = button, ButtonUrl = url, Subject = subject, Heading = heading,
            Body = previous
                ? $"Merhaba {{FirmaAdi}},\n\n{text}\n\n- {string.Join("\n- ", features)}\n\n{WhatsAppLine}{closing ?? "Sorunuz olursa bu maile yanıt verin, size kısaca gösterelim."}\n\nİyi çalışmalar,\nÇevikPOS"
                : $"Merhaba, nasılsınız?\n\n{intro}\n\n{text}\n\n- {string.Join("\n- ", features)}\n\n{WhatsAppLine}{closing ?? "Merak ettiğiniz bir şey olursa bu maile yazın, ben cevaplarım."} İlgilenmezseniz de hiç sorun değil, hayırlı işler dilerim.\n\nMelik, ÇevikPos"
        };
    }
}
