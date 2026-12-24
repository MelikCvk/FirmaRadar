# FirmaRadar yayın kılavuzu

Ana dala (`master`) gelen her push'ta GitHub Actions testleri çalıştırır, geçerse siteyi Plesk'e yükler. Diğer dallar yalnızca test edilir.

## İlk yayından önce

1. **Google anahtarı:** Eski anahtar herkese açık depoda göründü. Google Cloud'da silin, yenisini oluşturun; yalnızca **Places API (New)** ve sunucunun IP adresiyle sınırlayın, günlük kota koyun.
2. **Plesk:** Alt alan adını ve SSL sertifikasını açın. Veritabanı açmanız gerekmez; uygulama kendi veritabanını `App_Data/firmaradar.db` dosyasında kurar.
3. **GitHub → Settings → Secrets and variables → Actions:**

   | Secret | Değer |
   |---|---|
   | `FTP_USERNAME`, `FTP_PASSWORD` | QR Menü'de kullanılan Plesk FTP hesabı |
   | `GOOGLE_API_KEY` | Yeni Google anahtarı |
   | `YEDEK_ANAHTARI` | En az 20 karakter rastgele şifre (gece yedeği için) |

   Alan adı farklıysa Variables sekmesinde `SITE_HOST` tanımlayın (boşsa `firmaradar.cevikpos.com`).

4. Değişiklikleri `master` dalına alın; yayın kendiliğinden başlar.
5. Site "App_Data klasörüne yazma izni" isterse Plesk → Dosya Yöneticisi → `App_Data` → İzinler'den uygulama havuzu kullanıcısına yazma izni verin.
6. Siteyi açın. Sunucudaki `App_Data/kurulum-kodu.txt` dosyasındaki kodla yönetici hesabınızı oluşturun.

## Site açılınca

**Yönetim → Site Ayarları** ekranında:

1. Destek e-postası, unvan, adres ve vergi bilgileri. Yasal sayfalar bunlarla tamamlanır; metinler taslaktır, satıştan önce bir hukukçuya okutun.
2. Sistem maili (SMTP). Girilmezse "Şifremi unuttum" kapalı kalır, şifreyi yönetim ekranından siz sıfırlarsınız. Kaydettikten sonra deneme maili gönderin.
3. PayTR mağaza bilgileri (onay gelince). PayTR panelinde Bildirim URL: `https://firmaradar.cevikpos.com/odeme/bildirim`. Önce test modunda bir ödeme deneyin.

4. Havale: IBAN ve hesap adı. Müşteri "ödemeyi yaptım" der, siz Yönetim ekranından tek tıkla paketi açarsınız.
5. **Marka** ve **Site içeriği** ekranlarından logo, renk ve ana sayfa yazıları.

## Bilinmesi gerekenler

- **Yedek:** Her gün `App_Data/yedekler` içine bir kopya alınır (son 14). Ayrıca `YEDEK_ANAHTARI` secret'ı tanımlıysa her gece bütün veri şifrelenip GitHub'da 30 gün saklanır (Actions → "Yedek"). Depo herkese açık olduğu için anahtar uzun ve rastgele olmalı; ayrıca güvenli bir yerde saklayın, kaybolursa yedekler açılamaz.
- **Geri dönmek:** Actions → "Geri yükle" → tarih → "Eminim". Önce o anki hal de yedeklenir.
- **`anahtarlar` klasörü** kaybolursa kayıtlı mail ve SMS şifreleri yeniden girilmelidir.
- **Paket ve süre:** Yeni müşteri 14 gün Starter kullanır. Uzatma, paket ve şifre sıfırlama **Yönetim** ekranındadır. PayTR bilgileri girilince müşteri **Paketim** ekranından kendisi de satın alır.
- **Kayıtları kapatmak, bakım modu:** Yönetim → Site Ayarları.
- **Durum:** `/saglik` adresi site çalışıyorsa `tamam`, çalışmıyorsa nedenini yazar.

## Kendi bilgisayarınızda

.NET 10 SDK gerekir. `FirmaRadar` klasöründe `dotnet run` yeterlidir; veritabanı `FirmaRadar/App_Data` içinde kendiliğinden kurulur (git'e girmez). Firma aramayı denemek için `FirmaRadar/App_Data/ayarlar.json`:

```json
{ "GoogleApi": { "ApiKey": "..." } }
```

Testler: `dotnet test tests/FirmaRadar.Testler`
