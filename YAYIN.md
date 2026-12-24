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

   Alan adı farklıysa Variables sekmesinde `SITE_HOST` tanımlayın (boşsa `firmaradar.cevikpos.com`).

4. Değişiklikleri `master` dalına alın; yayın kendiliğinden başlar.
5. Site "App_Data klasörüne yazma izni" isterse Plesk → Dosya Yöneticisi → `App_Data` → İzinler'den uygulama havuzu kullanıcısına yazma izni verin.
6. Siteyi açın. Sunucudaki `App_Data/kurulum-kodu.txt` dosyasındaki kodla yönetici hesabınızı oluşturun.

## Site açılınca

**Yönetim → Site Ayarları** ekranında:

1. Destek e-postası, unvan, adres ve vergi bilgileri. Yasal sayfalar bunlarla tamamlanır; metinler taslaktır, satıştan önce bir hukukçuya okutun.
2. Sistem maili (SMTP). Girilmezse "Şifremi unuttum" kapalı kalır, şifreyi yönetim ekranından siz sıfırlarsınız. Kaydettikten sonra deneme maili gönderin.
3. PayTR mağaza bilgileri (onay gelince). PayTR panelinde Bildirim URL: `https://firmaradar.cevikpos.com/Billing/Callback`. Önce test modunda bir ödeme deneyin.

## Bilinmesi gerekenler

- **Yedek:** Her gün `App_Data/yedekler` içine bir kopya alınır, son 14 kopya durur. Repo herkese açık olduğu için yedek GitHub'a gönderilmez. Sunucu tamamen kaybolursa bu kopyalar da kaybolur; ara sıra `App_Data` klasörünü bilgisayarınıza indirin ya da Plesk yedeğini açın.
- **Geri dönmek:** Plesk'te uygulamayı durdurun, istediğiniz yedeği `firmaradar.db` adıyla kopyalayın, varsa `firmaradar.db-wal` ve `firmaradar.db-shm` dosyalarını silin, uygulamayı başlatın.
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
