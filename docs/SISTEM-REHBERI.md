# FirmaRadar sistem rehberi

Bir sorun olduğunda önce **Hızlı arıza tablosu**na bakın. Yollar `FirmaRadar/` klasörüne göredir.

## 1. Hızlı arıza tablosu

| Belirti | İlk bakılacak yer |
|---|---|
| Site açılmıyor | `/saglik` nedenini yazar. GitHub Actions → "FirmaRadar yayını" son çalışma. `App_Data` yazma izni |
| Güncelleme ekranında kaldı | Actions → son çalışma → Re-run jobs. Sunucuda `app_offline.htm` kalmış olabilir |
| Yayın "FTP sunucusu cevap vermiyor" | Barındırmanın güvenlik duvarı; bir süre sonra Re-run. Siteye dokunulmamıştır |
| Firma araması sonuç vermiyor | Yönetim → Site ayarları → Google anahtarı. Google Cloud'da Places API (New) açık mı, faturalama ve kota |
| Ücretsiz arama görünmüyor ya da "veri yenileniyor" diyor | Sunucuda `App_Data/firma-verisi-*.db` yok ya da okunamıyor. GitHub → Actions → "Firma verisi" → Run workflow. Veri her ayın 22'sinde kendiliğinden yenilenir |
| E-posta bulunmuyor | Google e-posta vermez; adres firmanın sitesinden okunur (`Services/EmailFinder.cs`). Sitesi olmayan, adresini yazmayan ya da robotu engelleyen firmada çıkmaz |
| Mail gitmiyor | Ayarlar → Mail: sunucu, port, şifre. Gönderimler → ayrıntıda her firmanın hatası yazar. Paket mail sınırı |
| Mail istenmeyene düşüyor | Alan adında SPF, DKIM, DMARC kayıtları; günlük sayıyı düşük başlatıp artırın |
| Mailde görsel çıkmıyor | Görsel herkese açık bir https adresinde ve PNG/JPG olmalı; alıcının programı görselleri kapatmış olabilir |
| "Şifremi unuttum" yok | Yönetim → Site ayarları → Sistem maili boş |
| Müşteri havale yaptı | Yönetim ana ekranı → "Ödendi, paketi aç" |
| Havale seçeneği görünmüyor | Yönetim → Site ayarları → Havale: IBAN ve hesap adı |
| Kartla ödeme yok | PayTR bilgileri boş ya da bildirim adresi tanımsız (`/odeme/bildirim`) |
| Ana sayfada yazı yanlış | Yönetim → Site içeriği |
| Logo, renk eski | Yönetim → Marka. Telefona kurulu uygulamanın simgesini telefon geç yeniler |
| Silinen firma nerede | Firmalarım → Çöp kutusu (30 gün) |
| Google ile giriş | Yönetim → Site Ayarları → Google ile giriş (Client ID ve secret). Boşsa düğme görünmez |
| Google'da çıkan sektör sayfaları | `/firma-listesi`; sayılar açık veriden gelir. Yeni sektör: `Helpers/SektorSayfalari.cs`, yeni rehber: `Helpers/Konular.cs` |
| Hata kayıtları | Yönetim → Kayıtlar |

## 2. Genel yapı

- **Müşteri (Tenant):** her firma hesabı kendi listesini, şablonlarını, mail ve SMS bilgisini görür.
- **Yönetici (SuperAdmin):** hiçbir müşteriye bağlı değildir. Kendi eklediği firmalara, Ayarlar → Mail Ayarları'ndaki hesaptan mail gönderir; müşterilerin listelerine gönderemez.
- **Veri:** `App_Data` klasörü. Git'e girmez, yayın dokunmaz.

| `App_Data` içinde | Ne |
|---|---|
| `firmaradar.db` | Bütün kayıtlar |
| `firma-verisi-*.db` | Ücretsiz aramanın verisi (Overture Maps, İstanbul). Yalnızca okunur, yedeğe girmez; `firma-verisi.yml` yeniler. Sektör karşılıkları: `Helpers/AcikVeriSektor.cs` |
| `ayarlar.json` | Google anahtarı ve site adresi (yayın yazar) |
| `anahtarlar/` | Kayıtlı şifreleri çözen anahtarlar; kaybolursa mail/SMS şifreleri yeniden girilir |
| `marka/` | Yüklenen logo ve üretilen simgeler |
| `bakim.htm` | Güncelleme sırasında görünen ekran |
| `yedekler/` | Günlük kopyalar (son 14) |

## 3. Adresler

Tam liste `Helpers/Adresler.cs`. Başlıcaları: `/` tanıtım, `/giris`, `/kayit`, `/panel`, `/firmalar`, `/firma-ara`, `/mail`, `/mail-sablonlari`, `/tek-mail`, `/sms`, `/whatsapp`, `/gonderimler`, `/paketim`, `/ayarlar`, `/yonetim`, `/yonetim/icerik`, `/yonetim/marka`, `/yonetim/ayarlar`.

## 4. Mail

1. **Şablon:** `/mail-sablonlari`. "Tasarımlı gönder" açıksa logo, renkli başlık, görsel ve düğmeyle gider; kapalıysa düz yazı.
2. **Ürün tasarımları:** ÇevikPOS ürünlerinin 6 maili yöneticinin Mail kampanyaları ekranında hazırdır. İstenirse Mail şablonları → "Ürün tasarımlarını hesaba kopyala" ile bir müşteriye verilir. Metinleri `Services/ProductMailTemplates.cs` ilk kurulumda yazar, sonra panelden değişir.
3. **Deneme:** "Deneme gönder" yöneticide yazılan adrese, müşteride giriş e-postasına gider.
4. **Gönderim:** tekil ya da toplu (`Services/BulkWorker.cs`). Aynı ileti aynı firmaya ikinci kez gitmez, listeden çıkan atlanır.
5. **E-posta bulma:** `Services/EmailDiscoveryWorker.cs` sırayla siteleri okur; ana sayfa, iletişim, KVKK ve kurumsal sayfalar, gizlenmiş adresler.

Ticari ileti kuralları (İYS, KVKK) gönderene aittir.

## 5. Arka plan işleri

| İş | Ne zaman | Dosya |
|---|---|---|
| Toplu gönderim | Sürekli | `Services/BulkWorker.cs` |
| E-posta bulma | Sürekli | `Services/EmailDiscoveryWorker.cs` |
| Günlük kopya, eski kayıt ve çöp temizliği | Saatte bir denetler | `Services/BackupService.cs` |
| Şifreli dış yedek | Her gece | `.github/workflows/yedek.yml` |

## 6. Yayın, yedek, geri yükleme

Ayrıntı: `YAYIN.md`. `master`'a push testleri çalıştırır, geçerse yayınlar. Geri dönmek: Actions → "Geri yükle".

## 7. Testler

`tests/FirmaRadar.Testler` (sunucu tarafı), `araclar/gez/gez.js` (gerçek tarayıcı, 5 ekran boyu). `.github/scripts/yedek.sh` yerel bir FTPS sunucusuyla denenebilir (`FTP_SERVER`).

## Bugün listesi ve takip günü

- Kurallar `Helpers/Takip.cs` içindedir; tek alan `Lead.FollowUpAt`.
- İlk mesajdan (mail, SMS, WhatsApp) 3 gün sonra cevap işaretlenmediyse firma bir kez hatırlatmaya düşer. Hatırlatma yazılınca, cevap gelince ya da "Gerek yok" denince kapanır.
- Elle gün verilen firma o gün "Aranacak" listesindedir. Sonuç düğmeleri (`/firmalar/takip/{id}`) durumu, günü ve notu birlikte işler.
- Hiçbir şey kendiliğinden gönderilmez.
- Seçilen firmalar `/tek-mail?firmalar=1,2` ve `/whatsapp?firmalar=1,2` adresleriyle taşınır (en çok 30); `tur=hatirlatma` hatırlatma metnini seçer.

## Firma alanları (yalnız yönetici)

- `Services/SiteAnalizi.cs` yöneticinin bakılmamış (`SiteState` boş) firmalarının sitesini arka planda gezer; QR menü, menü sayfası ve online randevu arar. Müşteri hesaplarının firmalarına bakmaz.
- `Helpers/FirmaAlani.cs` ürünü sektörden, alanı site sonucundan bulur. Siteye ulaşılamazsa ya da içerik okunamazsa "yok" denmez, firma "Elle bakılacak" alanına düşer.
- Alan Firmalarım'dan elle değiştirilir (`/firmalar/alan`). Site adresi değişirse firmaya yeniden bakılır.
- Tek tek mail ve WhatsApp ekranlarında her firmaya kendi ürününün metni seçilir. Ürünü zaten olan ve belirsiz firmalar "hepsini seç" ile işaretlenmez.

## İndirim kodları ve kampanya duyurusu (Yönetim → Kampanya)
- Kod: `Models/IndirimKuponu.cs`, iş kuralı `Services/KuponServisi.cs`. 3–20 karakter (A-Z, 0-9, -), yüzde (1–90) ya da tutar; isteğe bağlı paket, son gün (o günün sonu), kullanım sınırı, durdur/aç.
- İndirim fiyatın %90'ını geçmez, en az 1 TL ödenir. Müşteri bir kodu bir kez kullanır. Kullanım sayılan: başarısız olmayan kart ödemesi ve havale siparişi; müşterinin kendi bekleyen havalesi kendi hakkını yemez.
- Akış: Paketim `?kupon=KOD` → indirimli fiyat → kart (`PaytrService.StartAsync`) ya da havale; `PaymentOrder.Coupon` / `Discount` saklanır.
- Duyuru: `Services/KampanyaDuyurusu.cs` (SystemSettings `kampanya.*`), parça `Views/Shared/_KampanyaDuyurusu.cshtml`, `wwwroot/js/kampanya.js`, `wwwroot/css/kampanya.css`. Görünümler: pencere, şerit, kayan yazı, köşe kartı (şerit ile kayan birlikte olmaz). Yer: site / panel / ikisi. Kod geçerli değilse duyuru kendiliğinden kalkar. Panelde yalnız ödemesi olmayan müşteriye, Paketim dışında çıkar. Her kayıtta sürüm artar; kapatan ziyaretçiye yeni kayda kadar çıkmaz. Önizleme: `/?kampanya-onizle=1`.
