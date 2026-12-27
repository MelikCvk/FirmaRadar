namespace FirmaRadar.Helpers
{
    /// <summary>
    /// Google için sektör sayfaları (/firma-listesi/istanbul-dis-klinigi). Sayılar canlı açık veriden gelir (AcikVeri.Ozetler); firma adı ya da telefonu gösterilmez.
    /// Sektör adı AcikVeriSektor tablosundakiyle aynı olmalı. Yeni sayfa için satır eklemek yeterlidir, site haritasına kendiliğinden girer.
    /// </summary>
    public static class SektorSayfalari
    {
        /// <param name="Ad">Sayfada geçen ad, küçük harfle ("diş kliniği").</param>
        /// <param name="Kime">Bu sektöre kimler satış yapar?</param>
        /// <param name="Ipucu">İlk görüşme için sektöre özel öneri.</param>
        public sealed record Sayfa(string Adres, string Sektor, string Ad, string Kime, string Ipucu)
        {
            public string Baslik => char.ToUpper(Ad[0], new("tr-TR")) + Ad[1..];
        }

        public static readonly Sayfa[] Liste =
        [
            new("restoran", "Restoran", "restoran", "Gıda ve içecek toptancıları, mutfak ekipmanı satanlar, yazarkasa ve sipariş sistemi firmaları, temizlik malzemesi tedarikçileri ve ajanslar.", "Öğle ve akşam servisinde aramayın. 15.00 ile 17.00 arası yetkiliye ulaşmak için daha uygundur; konuşmaya menüsü ya da konumuyla ilgili somut bir gözlemle başlayın."),
            new("kafe", "Kafe", "kafe", "Kahve ve tatlı üreticileri, makine kiralayan ve bakım yapan firmalar, QR menü ve adisyon programı satanlar, mobilya ve ambalaj tedarikçileri.", "Yeni açılan kafeler tedarikçisini henüz seçmemiş olabilir. Yorum sayısı az olanlardan başlamak iyi bir ilk elemedir."),
            new("pastane-firin", "Pastane / Fırın", "pastane ve fırın", "Un, yağ ve pasta malzemesi toptancıları, fırın ve soğutucu satanlar, ambalaj firmaları.", "Üretim sabahın erken saatinde biter. Öğleden önce arayın ve numune göndermeyi teklif edin."),
            new("market", "Market / Bakkal", "market ve bakkal", "Gıda ve içecek dağıtıcıları, raf ve soğutucu firmaları, barkod ve stok programı satanlar.", "Zincir şubelerinde satın alma merkezden yapılır. Tek şubeli işletmeleri ayırıp önce onlarla konuşun."),
            new("kuafor", "Kuaför", "kuaför", "Saç bakım ürünü ve cihaz satanlar, randevu programı firmaları, salon mobilyacıları, sosyal medya ajansları.", "Hafta sonu ve cuma günü yoğundur. Salı ve çarşamba sabahı aramak daha rahat bir görüşme sağlar."),
            new("guzellik-merkezi", "Güzellik Merkezi / Estetik Merkezi", "güzellik merkezi", "Cihaz satan ve bakımını yapan firmalar, kozmetik toptancıları, randevu ve müşteri takip programları, reklam ajansları.", "Karar çoğu zaman işletme sahibindedir. Cihaz ya da ürün satıyorsanız ilk mesajda eğitim ve teknik destek sunup sunmadığınızı yazın."),
            new("dis-klinigi", "Diş Kliniği", "diş kliniği", "Dental malzeme ve cihaz firmaları, diş laboratuvarları, klinik yazılımları, tıbbi atık ve temizlik firmaları, ajanslar.", "Telefonu çoğunlukla danışma açar. Hekime değil, satın alma ya da işletme sorumlusuna ulaşmak istediğinizi söyleyin ve kısa bir bilgi maili için adres isteyin."),
            new("veteriner", "Veteriner", "veteriner kliniği", "Mama ve ilaç dağıtıcıları, klinik ekipmanı satanlar, hasta takip programı firmaları.", "Muayene saatleri dışında, sabah açılıştan hemen sonra arayın. Çoğu klinikte karar veren kişi hekimin kendisidir."),
            new("eczane", "Eczane", "eczane", "Kozmetik ve takviye ürün firmaları, raf ve tabela üreticileri, eczane yazılımları, güvenlik sistemi satanlar.", "Nöbet günlerinde yoğunluk artar. İlk mesajda ürünün belgelerini ve iade koşulunu açıkça yazmak güven verir."),
            new("oto-servis", "Oto Servis", "oto servis", "Yedek parça ve yağ dağıtıcıları, lift ve teşhis cihazı satanlar, servis takip programları, iş kıyafeti firmaları.", "Sanayi sitelerinde servisler yan yanadır. Aynı mahalledekileri tek listede toplayıp ziyareti bir güne sığdırın."),
            new("emlak-ofisi", "Emlak Ofisi", "emlak ofisi", "İlan ve portföy programı satanlar, fotoğraf ve video çekimi yapanlar, tabela ve matbaa firmaları, sigorta acenteleri.", "Emlak ofisleri telefona hızlı döner. Kısa bir WhatsApp mesajı çoğu zaman mailden önce yanıt alır."),
            new("mali-musavir", "Muhasebe / Mali Müşavirlik", "mali müşavir ve muhasebe ofisi", "Ön muhasebe ve e-fatura programları, ofis malzemesi satanlar, danışmanlık firmaları.", "Beyanname haftalarında aramayın. Ayın son günleri yerine ilk yarısının sakin günlerini seçin."),
            new("avukat", "Avukatlık / Hukuk Bürosu", "avukat ve hukuk bürosu", "Dosya takip programları, tercüme büroları, ofis malzemesi ve temizlik firmaları.", "Gündüz duruşmada olabilirler. Kısa bir mail bırakıp öğleden sonra aramak daha iyi sonuç verir."),
            new("temizlik-firmasi", "Temizlik Firması", "temizlik firması", "Temizlik kimyasalı ve makine satanlar, iş kıyafeti üreticileri, personel ve iş takip programları.", "Toplu alımda fiyat kadar teslim süresi de önemlidir. İlk teklifinizde ikisini birlikte yazın."),
            new("insaat-firmasi", "İnşaat Firması / Müteahhit", "inşaat firması", "Yapı malzemesi satanlar, iskele ve makine kiralayanlar, iş güvenliği firmaları, mimarlık ofisleri.", "Merkez ofis ile şantiye farklı yerde olabilir. Ararken satın alma sorumlusunu ve devam eden projeyi sorun."),
            new("mimarlik-ofisi", "Mimarlık Ofisi", "mimarlık ofisi", "Yapı ve dekorasyon malzemesi üreticileri, aydınlatma firmaları, çizim ve görselleştirme hizmeti verenler.", "Mimarlar ürünü projeye yazan kişidir. Fiyat listesi yerine teknik doküman ve numune göndermeyi önerin."),
            new("mobilya-magazasi", "Mobilya Mağazası", "mobilya mağazası", "Mobilya üreticileri, kumaş ve aksesuar satanlar, nakliye ve montaj ekipleri, e-ticaret firmaları.", "Mağazalar hafta sonu satışa odaklanır. Hafta içi sabah saatlerini tercih edin."),
            new("otel", "Otel", "otel", "Tekstil ve buklet malzemesi satanlar, rezervasyon programları, temizlik ve çamaşırhane firmaları, gıda dağıtıcıları.", "Resepsiyon satın alma yapmaz. Satın alma ya da kat hizmetleri sorumlusunun adını ve mailini isteyin."),
            new("spor-salonu", "Spor Salonu / Fitness Merkezi", "spor salonu", "Spor aleti satan ve bakımını yapan firmalar, üyelik programları, sporcu gıdası dağıtıcıları.", "Akşam saatleri en yoğun zamandır. Öğle öncesi arayın; ocak ve eylül öncesi üyelik dönemine hazırlık için iyi bir zamandır."),
            new("kres-anaokulu", "Kreş / Anaokulu", "kreş ve anaokulu", "Eğitim materyali ve oyuncak satanlar, yemek ve servis firmaları, okul yönetim programları.", "Alımların çoğu dönem başlamadan planlanır. Yaz başında ulaşmak, eylülde aramaktan iyidir.")
        ];

        /// <summary>Şehir adı veri dosyasından gelir: "istanbul-dis-klinigi".</summary>
        public static string Kod(string il, Sayfa s) => AcikVeriSektor.Sade(il).Replace(' ', '-') + "-" + s.Adres;
    }
}
