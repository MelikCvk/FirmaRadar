using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    /// <summary>ÇevikPOS ürünlerinin tanıtım mailleri. Yalnızca yönetici görür; istediği müşteri hesabına kopyalar. Metinler panelden değişir.</summary>
    public static class ProductMailTemplates
    {
        public const string SeedKey = "MailTasarimi", ImageKey = "MailGorseli", WhatsAppKey = "MailWhatsApp", BenefitKey = "MailKazanc2";
        public const string WhatsAppLine = "WhatsApp'tan yazın: {WhatsApp}\n\n";

        /// <summary>Bütün müşterilerin kullanabileceği ürünsüz tasarım.</summary>
        public static MailTemplate General() => new()
        {
            TemplateName = "Tasarımlı Tanıtım", IsSystemTemplate = true, IsDesigned = true, Color = "#1F3A5F",
            Subject = "{FirmaAdi} için kısa bir tanıtım",
            Heading = "İşinizi kolaylaştıracak bir önerimiz var",
            Body = "Merhaba {FirmaAdi},\n\nSize ürün ve hizmetlerimizi kısaca tanıtmak istiyoruz.\n\n- Birinci avantajınızı yazın\n- İkinci avantajınızı yazın\n- Üçüncü avantajınızı yazın\n\nİlginizi çekerse bu maile yanıt vermeniz yeterli.\n\nİyi çalışmalar."
        };

        /// <param name="Text">Girişten sonraki paragraf.</param>
        /// <param name="Features">"Özellik: ne kazandırdığı". Her satır ürünün kendi sitesinde yazan bir özelliktir.</param>
        private record Pitch(string Subject, string Heading, string Text, string[] Features, string? Button = null, string? Url = null);

        private static readonly Dictionary<string, Pitch> Pitches = new()
        {
            ["qrmenu"] = new("{FirmaAdi} için masadan mutfağa sipariş sistemi", "Sipariş masadan mutfağa, bara ve garsona anında düşsün",
                "Bu yalnızca telefonda açılan bir menü değil. Misafiriniz QR kodu okutup siparişini verir; mutfak, bar ve garson kendi ekranında kendi işini görür.",
                ["Masadan sipariş: Misafir ürünü ve porsiyonu seçer, notunu yazar, garson beklemeden gönderir.",
                 "Mutfak ekranı: Sipariş masa numarasıyla sesli düşer, misafir hazır olduğunu telefonundan görür.",
                 "Bar ekranı: Bar yalnızca kendi içeceklerini görür, mutfağın siparişiyle karışmaz.",
                 "Garson ekranı: Garson çağıran, hesap isteyen ve servise hazır sipariş aynı ekrana sesli gelir.",
                 "Ek cihaz almazsınız: Bu ekranlar elinizdeki telefon ya da tablette açılır.",
                 "Baskı masrafı yok: Bütün fiyatları tek sayfada değiştirin, menüde anında görünsün.",
                 "20 dilde menü: Turist misafiriniz menüyü kendi dilinde okur.",
                 "Kurulum bizden: Menünüzü ücretsiz giriyoruz, siz yalnızca QR'ları masaya koyuyorsunuz."],
                "Örnek menüyü aç", "https://qrmenu.cevikpos.com/ornek-kafe"),
            ["davetiye"] = new("{FirmaAdi} müşterilerine müzikli dijital davetiye", "Açılınca müziği çalan, kimin geleceğini söyleyen davetiye",
                "Düğün, nişan, kına ve özel günler için hazırlanır, WhatsApp'tan tek linkle paylaşılır. Misafir hiçbir uygulama indirmez.",
                ["Müzikli, animasyonlu açılış: Davetiye bir dokunuşla açılır, seçilen müzik çalar.",
                 "Kaç kişi geleceği belli: Misafir \"Katılacağım\" der, kişi sayısıyla listeye düşer, Excel'e aktarılır.",
                 "Yol tarifi ve takvim: Misafir tek dokunuşla yolu bulur, tarihi telefonuna kaydeder.",
                 "Baskı ve kargo beklenmez: Davetiye fotoğraflı önizlemeyle WhatsApp'tan gider.",
                 "Anı albümü ve hediye (pakete göre): Misafirler fotoğraflarını yükler, IBAN'ı tek dokunuşla kopyalar."]),
            ["iadego"] = new("{FirmaAdi} için iade ve alacak takibi", "Rafta unutulan iade, firmada kalan paranızdır",
                "Bozuk, hasarlı ya da tarihi geçen ürünü o anda kaydedin. Firma temsilcisi geldiğinde listeniz ve tutanağınız hazır olsun.",
                ["10 saniyede kayıt: Firmayı seçin, adedi girin, isterseniz fotoğrafını ekleyin.",
                 "Alacağınız ortada: Hangi firmada kaç iade ve ne kadar tutar beklediğini tek ekranda görün.",
                 "Gecikeni hatırlatır: 3 ve 7 günü geçen iadeler renkle işaretlenir, bildirim gelir.",
                 "Tartışma biter: Teslim alanın adıyla yazdırılabilir tutanak hazırlanır.",
                 "Bütün şubeler bir arada: Personel kendi şubesini görür, siz hepsini.",
                 "Muhasebeye hazır: Firma ve şube raporları tek dokunuşla Excel'e aktarılır."]),
            ["cevikpos"] = new("Yakında: {FirmaAdi} için internetsiz de çalışan kasa", "Yakında: internet kesilse de süren satış",
                "Adı ÇevikPOS. Kasa, stok ve şubeler tek yazılımda olacak.",
                ["Kasa durmayacak: İnternet kesilse de satış sürecek, bağlantı gelince veriler buluta aktarılacak.",
                 "Hızlı satış ekranı: Yoğun saatte müşteri kasada beklemesin diye hazırlanıyor.",
                 "Şubeler tek merkezde: Satışı ve stoğu şube şube dolaşmadan göreceksiniz."]),
            ["rendy"] = new("{FirmaAdi} için 7/24 randevu alan sayfa", "Siz çalışırken randevularınız kendiliğinden dolsun",
                "Müşteriniz boş saatlerinizi görür, uygulama indirmeden randevusunu kendisi alır. Siz telefona değil işinize bakarsınız.",
                ["7/24 randevu: İşletmeniz kapalıyken de müşteri yerini ayırtır.",
                 "WhatsApp hatırlatması: 1 gün ve 2 saat önce kendiliğinden gider, unutulan randevuyu azaltır.",
                 "Online kapora: İsterseniz randevu kaporayla kesinleşir, saatiniz boşa gitmez.",
                 "Çift randevu yok: Aynı saate iki kişi yazılamaz.",
                 "Gün sonu hazır: Kasa, kalan seanslar ve personel primi kendiliğinden hesaplanır.",
                 "14 gün ücretsiz: Kart istenmez, kurulum yaklaşık 10 dakika sürer."],
                "Ücretsiz deneyin"),
            ["firmaradar"] = new("{FirmaAdi} için hazır müşteri listesi", "Müşteri aramakla uğraşmayın, listeniz hazır gelsin",
                "Sektörü ve ilçeyi seçin, firmalar telefonu ve sitesiyle listenize düşsün. Aramadan satışa her şey tek panelde.",
                ["Tek taramada 600 firmaya kadar: 276 hazır sektörden seçin, birkaç ilçeyi birlikte tarayın.",
                 "İletişim bilgisi yanında: Telefon ve site gelir, sitesinde e-postası yazan firmanın adresi de bulunur.",
                 "Tek yerden ulaşın: Mail ve SMS kendi adresinizden, kendi başlığınızdan gider.",
                 "Kimse iki kez rahatsız edilmez: İletiyi almış ya da listeden çıkmış firma atlanır.",
                 "Kimde kaldığınız belli: Aranacak, teklif verildi, müşteri oldu; hepsi listede.",
                 "14 gün ücretsiz: Kart bilgisi istenmez."],
                "Ücretsiz deneyin")
        };

        /// <summary>QR Menü'nün mutfak, bar ve garson ekranlarından önceki metni; yalnız eski şablonu tanımak için.</summary>
        private static readonly Pitch FirstQrMenu = new("{FirmaAdi} için masadan siparişli QR menü", "Misafir masadan sipariş versin, siz servise yetişin",
            "Bu yalnızca telefonda açılan bir menü değil. Misafiriniz masadaki QR kodu okutur, siparişini verir, garsonu çağırır, hesabı ister.",
            ["Masadan sipariş: Misafir ürünü seçer, sipariş mutfak ekranına sesli düşer.",
             "Garson ve hesap çağrısı: Hangi masanın çağırdığı ekranda görünür, kimse el kaldırıp beklemez.",
             "Baskı masrafı yok: Bütün fiyatları tek sayfada değiştirin, menüde anında görünsün.",
             "20 dilde menü: Turist misafiriniz menüyü kendi dilinde okur, çeviri kendiliğinden yapılır.",
             "Yanında iyi gider: Kahvenin yanına tatlıyı menü önerir, sepetin büyümesine yardım eder.",
             "Kurulum bizden: Menünüzü ücretsiz giriyoruz, siz yalnızca QR'ları masaya koyuyorsunuz."],
            "Örnek menüyü aç", "https://qrmenu.cevikpos.com/ornek-kafe");

        public static MailTemplate[] All() => Pitched(Pitches);

        private static MailTemplate[] Pitched(IReadOnlyDictionary<string, Pitch> pitches) => [.. Build(previous: false).Select(x =>
        {
            var p = pitches[Code(x)];
            var parts = x.Body.Split("\n\n"); // selam, giriş, metin, maddeler, WhatsApp, kapanış, imza
            (parts[2], parts[3]) = (p.Text, "- " + string.Join("\n- ", p.Features));
            (x.Subject, x.Heading, x.Body) = (p.Subject, p.Heading, string.Join("\n\n", parts));
            (x.ButtonText, x.ButtonUrl) = (p.Button ?? x.ButtonText, p.Url ?? x.ButtonUrl);
            return x;
        })];

        private static string Code(MailTemplate x) => Path.GetFileNameWithoutExtension(x.LogoUrl!);

        /// <summary>Önceki sürümlerin metinleri, eskiden yeniye: panelden değiştirilmemiş şablonu tanımak için.</summary>
        public static MailTemplate[] Previous() => Build(previous: true);
        public static MailTemplate[] PreviousWarm() => Build(previous: false);
        public static MailTemplate[] PreviousBenefit() => Pitched(new Dictionary<string, Pitch>(Pitches) { ["qrmenu"] = FirstQrMenu });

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
