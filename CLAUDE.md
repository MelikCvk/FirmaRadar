# FirmaRadar: çalışma notları

ASP.NET Core MVC (.NET 10), EF Core + SQLite (`App_Data/firmaradar.db`). Neyin nerede olduğu: `docs/SISTEM-REHBERI.md`.

## Kurallar
- **README.md sistem rehberidir; her değişiklikle birlikte, aynı commit içinde güncellenir:**
  1. Yeni ekran, ayar, tablo, adres veya kural eklendiyse "Nereyi değiştireceğim?" tablosuna satır ekleyin (arıza bilgisi de varsa arıza tablosuna).
  2. "Son değişiklikler" tablosunun en üstüne tarih, ne değişti ve nerede olduğunu yazın.
  3. `python3 araclar/rehber.py` çalıştırın. Satır numaralarını ve `otomatik` işaretli tabloları o yazar; elle düzenlemeyin. Kaybolan bir yer varsa söyler.
  4. Koda bağlantı şöyle yazılır: `[[dosya/yolu.cs|satırda geçen metin]]`.
- Yanıtlar kısa ve Türkçe. Çalışan yapıyı bozma; her değişikliği teslimden önce test et, denenmemiş şeye "çalışıyor" deme.
- `master`'a push = canlı yayın. Görünüm değişikliği önce kullanıcıya gösterilir, onaydan sonra `master`'a alınır.
- Depo herkese açık: anahtar, şifre, veritabanı, yedek, müşteri verisi asla eklenmez. Sır sohbete de yazılmaz (GitHub Secrets ya da panel).
- Sahte indirim, sahte yorum, tutulmayan vaat yazılmaz.
- İmza "Bir ÇevikPOS ürünüdür" (kardeş ürünlerle aynı). Emoji yok.

## Yapı
- Adresler `Helpers/Adresler.cs` tablosunda; yeni sayfa eklenince satır da eklenir (yoksa adres üretilmez).
- Müşteri verisi `TenantId` ile ayrılır; her sorgu bununla süzülür. Silinen firma `DeletedAt` alır (çöp kutusu, genel sorgu filtresi).
- Panelden değişen yazı ve ayarlar `Services/SiteSettings.cs`; marka (logo, renk, yazı tipi) `Services/Marka.cs`.
- Tasarımlı mail `Services/MailDesign.cs`: mail programları için tablo + satır içi stil. Yeni CSS ya da WebP kullanma.
- Simge yazı tipi alt kümedir (`wwwroot/fonts/simge.woff2`); yeni simge için dosya yeniden üretilir.
- Model değişince: `dotnet ef migrations add Ad` (canlı veritabanı açılışta kendiliğinden güncellenir).

## Test
- `dotnet test tests/FirmaRadar.Testler`
- Tarayıcı turu: `dotnet publish FirmaRadar -c Release -o $G/site && node araclar/gez/gez.js $G` (`G` boş bir çalışma klasörü). Son satır "SORUN YOK" olmalı; ekran görüntüleri `$G/shot`.
