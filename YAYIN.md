# FirmaRadar yayın kılavuzu

Ana dala (`master`) gelen her push'ta GitHub Actions testleri çalıştırır, geçerse siteyi Plesk'e yükler. Diğer dallar yalnızca test edilir.

## İlk yayından önce

1. **Google anahtarı:** Eski anahtar herkese açık depoda göründü. Google Cloud'da silin, yenisini oluşturun; yalnızca **Places API (New)** ve sunucunun IP adresiyle sınırlayın, günlük kota koyun.
2. **Plesk:** Alan adını ve SSL sertifikasını açın. Boş bir SQL Server veritabanı ve kullanıcısı oluşturun. Tabloları uygulama kendisi kurar.
3. **GitHub → Settings → Secrets and variables → Actions:**

   | Secret | Değer |
   |---|---|
   | `FTP_USERNAME`, `FTP_PASSWORD` | Plesk FTP hesabı |
   | `DB_BAGLANTI` | `Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True` |
   | `GOOGLE_API_KEY` | Yeni Google anahtarı |

   | Değişken | Değer |
   |---|---|
   | `SITE_HOST` | Alan adı (boşsa `firmaradar.cevikpos.com`) |
   | `DESTEK_EPOSTA` | Müşterinin göreceği iletişim adresi (isteğe bağlı) |

4. Değişiklikleri `master` dalına alın; yayın kendiliğinden başlar.
5. Site "App_Data klasörüne yazma izni" isterse Plesk → Dosya Yöneticisi → `App_Data` → İzinler'den uygulama havuzu kullanıcısına yazma izni verin.
6. Siteyi açın. Sunucudaki `App_Data/kurulum-kodu.txt` dosyasındaki kodla yönetici hesabınızı oluşturun.

## Bilinmesi gerekenler

- **Yedek:** Plesk'te veritabanı için günlük yedek açın. `App_Data` klasörünü de yedekleyin: `anahtarlar` kaybolursa kayıtlı mail ve SMS şifreleri yeniden girilmelidir.
- **Paket ve süre:** Yeni müşteri 14 gün Starter kullanır. Uzatma, paket ve şifre sıfırlama **Yönetim** ekranındadır. İnternetten ödeme yoktur.
- **Kayıtları kapatmak:** `App_Data/ayarlar.json` içine `"Site": { "KayitAcik": false }` ekleyin.
- **Durum:** `/saglik` adresi site çalışıyorsa `tamam`, çalışmıyorsa nedenini yazar.

## Kendi bilgisayarınızda

.NET 10 SDK gerekir. `FirmaRadar/App_Data/ayarlar.json` dosyasını oluşturun (git'e girmez):

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=.\\SQLEXPRESS;Database=FirmaRadar;Trusted_Connection=True;TrustServerCertificate=True" },
  "GoogleApi": { "ApiKey": "" }
}
```

Uygulama, başka bir sürümün veritabanını (ör. `DbMusteriCrm`) açmaz ve ona dokunmaz; yeni bir veritabanı adı kullanın.

Testler için boş bir SQL Server bağlantısı verin: `TEST_SQL="Server=...;User Id=...;Password=...;TrustServerCertificate=True" dotnet test tests/FirmaRadar.Testler`
