namespace FirmaRadar.Helpers
{
    /// <summary>Google'da aranan konular için tanıtım sayfaları. Yeni sayfa için listeye satır eklemek yeterlidir; site haritasına kendiliğinden girer.</summary>
    public static class Konular
    {
        public sealed record Konu(string Adres, string Menu, string Baslik, string Aciklama, string Giris, (string Baslik, string Metin)[] Bolumler);

        public static readonly Konu[] Liste =
        [
            new("firma-bulma-programi", "Firma bulma programı", "Firma bulma programı",
                "Sektör ve ilçe seçerek firmaları telefonu, sitesi ve adresiyle listeleyin, kaydedin ve satışını tek panelden takip edin.",
                "Yeni müşteri aramak çoğu işletmede haritada tek tek gezip telefonları elle yazmak demek. Firma bulma programı bu işi bir aramaya indirir.",
                [
                    ("Hangi bilgiler gelir?", "Firma adı, telefon, internet sitesi, adres, Google puanı ve yorum sayısı. Sitesi olan firmaların sitesinde herkese açık bir iletişim e-postası varsa o da bulunur."),
                    ("Kimler kullanır?", "İşletmelere satış yapan herkes: yazılım ve ajanslar, toptancılar, tedarikçiler, ekipman ve bakım firmaları, matbaalar, sigorta ve danışmanlık ofisleri."),
                    ("Bulduktan sonra ne olur?", "Firma listenize kaydedilir. Durumunu, notunu ve ona ne zaman mail ya da SMS gönderdiğinizi aynı ekranda görürsünüz. Listeyi istediğiniz an Excel'e aktarabilirsiniz.")
                ]),
            new("google-haritalardan-firma-listesi", "Haritadan firma listesi", "Google Haritalar'dan firma listesi çıkarma",
                "İl, ilçe ve sektöre göre Google Haritalar'daki firmaları listeleyin, telefon ve internet sitesiyle Excel'e aktarın.",
                "Google Haritalar'da arama yapmak kolay, sonucu bir listeye çevirmek zor. Burada sonuç doğrudan seçilebilir ve kaydedilebilir bir liste olarak gelir.",
                [
                    ("Nasıl yapılır?", "Ülke, şehir ve ilçeleri girin, bir ya da birkaç sektör seçin. Gelen firmalardan istediklerinizi işaretleyip kaydedin. Aynı firma ikinci kez kaydedilmez."),
                    ("Bir aramada kaç firma gelir?", "Google her aramada en çok 60 firma verir. Daha geniş liste için ilçe, mahalle ve sektörleri ayrı ayrı taratın; listenizdeki firmalar yeniden gösterilmez, tek seferde 30 aramaya kadar birlikte çalışır."),
                    ("Listeyi dışarı alabilir miyim?", "Evet. Kayıtlı firmalarınız tek tıkla Excel'de açılan bir dosyaya iner.")
                ]),
            new("toplu-mail-ve-sms-gonderme", "Toplu mail ve SMS", "Firmalara toplu mail ve SMS gönderme",
                "Kayıtlı firmalarınıza kendi mail hesabınızdan ve kendi SMS başlığınızdan şablonla toplu mail ve SMS gönderin.",
                "Listeniz hazırsa sıra ulaşmakta. Şablonunuzu bir kez yazın, her firmaya kendi adıyla gitsin.",
                [
                    ("Kimin adından gider?", "Mail kendi adresinizden, SMS kendi onaylı başlığınızdan gider. Netgsm, İleti Merkezi, Verimor ve Mutlucell hesapları desteklenir."),
                    ("Aynı firmaya iki kez gider mi?", "Gitmez. Aynı iletiyi almış ya da listeden çıkmış firmalar kendiliğinden atlanır. Gönderim arka planda sürer, sayfayı kapatabilirsiniz."),
                    ("İzin gerekir mi?", "Ticari ileti kuralları (İYS ve KVKK) gönderen firma için geçerlidir. Gereken durumlarda göndermeden önce izin almalısınız. Her mailde listeden çıkma bağlantısı bulunur.")
                ]),
            new("potansiyel-musteri-bulma", "Potansiyel müşteri bulma", "Potansiyel müşteri bulma: adım adım rehber",
                "İşletmelere satış yapanlar için potansiyel müşteri bulma rehberi: doğru sektörü seçme, liste çıkarma, ilk mesaj ve takip.",
                "Yeni müşteri bulmanın zor yanı aramak değil, doğru firmaları seçip düzenli takip etmektir. Aşağıdaki sıra küçük bir ekiple de uygulanabilir.",
                [
                    ("1. Tek sektör ve tek bölge seçin", "Herkese aynı anda ulaşmaya çalışmak mesajı da sıradanlaştırır. Son on müşterinize bakın, en çok hangi sektör ve ilçeden geldiklerini bulun ve oradan başlayın."),
                    ("2. Kısa ve temiz bir liste çıkarın", "İlk tur için 30 ile 50 firma yeterlidir. Telefonu, sitesi ya da e-postası olmayanları ayırın; aynı firmayı iki kez yazmayın."),
                    ("3. Mesajı firmaya göre yazın", "Adını kullanın, ne gördüğünüzü bir cümleyle söyleyin ve tek bir soru sorun. Uzun tanıtım metni ilk mesajda okunmaz."),
                    ("4. Bir kez hatırlatın", "Yanıt gelmezse birkaç gün sonra tek bir hatırlatma yapın, sonra bırakın. İstemeyen firmayı listeden çıkarın."),
                    ("5. Sonucu yazın", "Kim yanıt verdi, kim teklif istedi, kim ilgilenmedi? Bu notlar bir sonraki turda hangi sektöre ağırlık vereceğinizi söyler."),
                    ("İzin konusu", "Ticari ileti ve kişisel veri kuralları (İYS ve KVKK) gönderen firma için geçerlidir. Toplu gönderimden önce kendi durumunuzu kontrol edin.")
                ]),
            new("musteri-takip-programi", "Müşteri takip programı", "Küçük işletmeler için müşteri takip programı",
                "Görüştüğünüz firmaları, notları ve gönderdiğiniz mail ve SMS'leri tek listede tutun. Excel tablosu yerine sade müşteri takip programı.",
                "Müşteri adayları defterde, telefonda ve ayrı ayrı Excel dosyalarında durunca hangisiyle ne konuşulduğu unutulur. Müşteri takip programı hepsini tek listede toplar.",
                [
                    ("Neyi takip edersiniz?", "Her firmanın iletişim bilgisi, satış durumu, notları ve ona gönderilen mail ile SMS'ler aynı ekrandadır. Listeyi duruma, sektöre ve iletişim bilgisine göre süzebilirsiniz."),
                    ("Excel'den farkı ne?", "Aynı firma ikinci kez eklenmez, silinen kayıt 30 gün çöp kutusunda bekler ve gönderimler kendiliğinden firmanın geçmişine yazılır. İstediğiniz an listenizi Excel'e aktarabilirsiniz."),
                    ("Telefonda çalışır mı?", "Evet. Kurulum gerekmez, tarayıcıdan açılır; isterseniz telefonunuza uygulama gibi ekleyebilirsiniz."),
                    ("Kimlere uygun?", "İşletmelere satış yapan küçük ekiplere. Karmaşık onay süreçleri olan büyük satış ekipleri için tasarlanmadı.")
                ])
        ];
    }
}
