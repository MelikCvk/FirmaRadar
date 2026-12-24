# FirmaRadar

Google Places üzerinden firma bulan, e-postalarını toplayan, mail ve SMS ile ulaşmayı ve satış takibini tek panelde birleştiren çok müşterili (multi-tenant) SaaS uygulaması.

## Neler yapar?

- **Firma arama:** İl, ilçe ve 276 hazır sektörle (ya da serbest metinle) Google Places araması, toplu kaydetme
- **E-posta bulma:** Kaydedilen firmaların sitelerinden arka planda iletişim e-postası bulma
- **Satış takibi:** Durum, not, arama, süzme ve Excel'e aktarma
- **Mail ve SMS:** Müşterinin kendi SMTP ve SMS hesabından (Netgsm, İleti Merkezi, Verimor, Mutlucell) tekil ya da arka planda toplu gönderim; düz ya da tasarımlı şablonlar, önizleme, listeden çıkma
- **Paketler:** 14 gün deneme, paket sınırları, PayTR ya da havale ile ödeme
- **Yönetim:** Müşteriler, paketler, marka, site içeriği, site ayarları, demo talepleri, ödemeler, işlem ve hata kayıtları, bakım modu

## Teknoloji

ASP.NET Core MVC (.NET 10), Entity Framework Core 10, SQLite, MailKit, Bootstrap 5, xUnit

## Çalıştırma

.NET 10 SDK yeterlidir; veritabanı ilk açılışta kendiliğinden kurulur.

```bash
cd FirmaRadar
dotnet run
```

İlk açılışta yönetici hesabı için istenen kod `FirmaRadar/App_Data/kurulum-kodu.txt` dosyasındadır.

Testler: `dotnet test tests/FirmaRadar.Testler`

Sunucuya yayın, yedek ve ayarlar: [YAYIN.md](YAYIN.md) · Neyin nerede olduğu ve arıza tablosu: [docs/SISTEM-REHBERI.md](docs/SISTEM-REHBERI.md)

## Güvenlik

Anahtar ve şifreler depoya konmaz. Panelden girilen SMTP, SMS, Google ve PayTR şifreleri şifreli saklanır; `App_Data` klasörü git'e girmez.
