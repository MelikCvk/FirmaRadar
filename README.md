<div align="center">

# 📡 FirmaRadar

### Google Places üzerinden firma keşfi yapan, uçtan uca **çok kiracılı (multi-tenant) SaaS** lead-generation & CRM platformu

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core%20MVC-5C2D91?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/apps/aspnet)
[![Entity Framework Core](https://img.shields.io/badge/EF%20Core-8.0-6DB33F?style=for-the-badge)](https://learn.microsoft.com/en-us/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Multi-Tenant](https://img.shields.io/badge/Architecture-Multi--Tenant%20SaaS-orange?style=for-the-badge)]()
[![Iyzico](https://img.shields.io/badge/Payments-Iyzico-00BFA6?style=for-the-badge)]()

[Özellikler](#-özellikler) • [Teknoloji Yığını](#%EF%B8%8F-teknoloji-yığını) • [Mimari](#-mimari--proje-yapısı) • [Veritabanı Şeması](#-veritabanı-şeması-özet) • [Kurulum](#-kurulum) • [API](#-genel-bakış-rest-api)

</div>

---

## 📖 Proje Hakkında

**FirmaRadar**, işletmelerin **Google Places API** üzerinden hedef müşteri/firma araması yapabildiği, bulunan firmalar için **otomatik e-posta keşfi (email discovery)** gerçekleştirebildiği ve bu firmalara **SMS/E-posta kampanyaları** ile ulaşabildiği, tamamen **çok kiracılı (multi-tenant) SaaS mimarisiyle** kurgulanmış bir **lead generation & mini CRM** platformudur.

Proje, klasik bir portföy/demo uygulamasının ötesinde; **abonelik planları, ödeme entegrasyonu (Iyzico), kullanım limitleri, webhook altyapısı, harici API erişimi, denetim (audit) logları ve ayrı bir SuperAdmin yönetim alanı** içeren, üretime yakın standartlarda tasarlanmış bir sistemdir.

### 🎯 Temel Kullanım Senaryosu
1. Kullanıcı (tenant) bir sektör ve bölge seçerek Google Places üzerinden firma araması yapar.
2. Bulunan firmalar **Lead** olarak sisteme kaydedilir.
3. Sistem, arka planda çalışan bir **worker servis** aracılığıyla bu firmaların web sitelerinden **e-posta adreslerini otomatik olarak keşfeder**.
4. Kullanıcı, elde ettiği lead listesine SMS/E-posta şablonlarıyla toplu iletişim kampanyası başlatabilir.
5. Tüm bu kullanım; tenant'ın abone olduğu **pakete göre limitlendirilir** (lead/SMS/mail kotası) ve **Iyzico** üzerinden faturalandırılır.

---

## ✨ Özellikler

### 🔍 Firma Keşfi & Lead Yönetimi
- **Google Places API** entegrasyonu ile sektör/bölge bazlı firma arama
- Bulunan sonuçların tek tıkla **Lead** olarak kaydedilmesi (arka planda kuyruklu iş / `SaveJobWorker`)
- Lead durum takibi (Yeni, İletişime Geçildi, Dönüşen vb.), notlar, arama & filtreleme
- **Otomatik E-posta Keşfi**: web sitesi verilen firmalar için arka planda (`EmailDiscoveryWorker`) e-posta adresi tarama/bulma işlemi, kaynak ve durum bilgisiyle (`Queued`, `Found`, `NotFound`, `Error`)
- CSV/Excel dışa aktarım (paket bazlı yetkilendirme ile — `HasExport`)

### 📣 İletişim & Pazarlama
- **E-posta gönderimi** (MailKit tabanlı `EmailService`) ve özelleştirilebilir mail şablonları (`MailTemplate`, `TemplateRenderService`)
- **SMS gönderimi** — **çoklu SMS sağlayıcı** desteğiyle sağlayıcı bağımsız mimari (`ISmsProvider` + `SmsProviderFactory`): İleti Merkezi, Mutlucell, Netgsm, NTS GSM, Verimor
- Tenant bazlı mail/SMS ayarları (kendi SMTP/SMS API bilgilerini tanımlayabilme)
- Gönderim geçmişi ve loglama (`EmailLog`, `SmsLog`)
- Arka planda kuyruklu toplu gönderim (`CommunicationJobWorker`)

### 🏢 Çok Kiracılı (Multi-Tenant) SaaS Altyapısı
- Her firma (tenant) kendi verisini, ayarlarını ve kullanım limitlerini izole biçimde yönetir
- **Abonelik planları** (`SubscriptionPlan`): lead/mail/SMS kotası, limitsiz paket desteği, öne çıkan paket rozeti, özellik bazlı yetkilendirme (export, SMS, e-posta)
- **Iyzico** ödeme altyapısı ile abonelik satın alma ve ödeme işlemleri (`IyzicoPaymentService`, `PaymentTransaction`)
- Deneme (trial) süresi yönetimi ve süre dolduğunda otomatik erişim kısıtlama (`TrialExpiredFilter`)
- Promosyon/indirim kodu sistemi (`PromoCodeService`)

### 🔌 Entegrasyon & Geliştirici Altyapısı
- **REST API (v1)** — tenant bazlı API anahtarı ile kimlik doğrulanan, `leads`, `status` gibi uç noktalar sunan harici erişim katmanı (`Controllers/Api/V1Controller`)
- **API Key yönetimi** — SHA-256 hash'lenmiş anahtarlar, rate limit, IP kısıtlama, scope (yetki) ve son kullanma tarihi desteği (`SystemApiKey`, `ApiKeyAuthMiddleware`)
- **Webhook altyapısı** — tenant'ların kendi uç noktalarına (`lead.saved`, `email.sent` vb.) HMAC imzalı event bildirimleri, deneme/log takibi (`WebhookService`, `WebhookLog`)
- Esnek **Entegrasyon Sağlayıcı** modeli — SMS/E-posta/Ödeme sağlayıcılarının alan bazlı, sistem veya tenant seviyesinde yapılandırılabilir tanımları (`IntegrationProviderDefinition`)

### 🛡️ Güvenlik & Yönetilebilirlik
- Session tabanlı kimlik doğrulama (`UserId`, `Role`, `TenantId`, `PackageName`)
- Hassas alanların (API anahtarı, şifre, token) **ASP.NET Core Data Protection** ile şifrelenerek saklanması (`CredentialEncryptionService`)
- **Denetim Kaydı (Audit Log)** — kritik işlemler loglanır; `password`, `secret`, `apikey`, `token` içeren alanlar otomatik olarak **maskelenir**
- Hata günlüğü (`AppErrorLog`) ve merkezi hata yönetimi (`ErrorController`)
- Telefon/e-posta doğrulama kodu altyapısı (`PhoneVerificationCode`, `PasswordResetToken`)
- Sistem yedekleme kayıtları (`BackupRecord`)

### 🧑‍💼 SuperAdmin Yönetim Paneli (ayrı Area)
Platformun tamamını yöneten, uygulamanın geri kalanından mimari olarak izole edilmiş (`Areas/SuperAdmin`) kapsamlı bir yönetim alanı:

| Modül | Açıklama |
|---|---|
| Dashboard | Genel platform istatistikleri |
| Tenants | Kiracı (müşteri firma) yönetimi |
| Plans | Abonelik paketleri yönetimi |
| Promotions | Promosyon kodu yönetimi |
| Integrations | SMS/E-posta/Ödeme sağlayıcı yapılandırmaları |
| API Keys | Sistem/tenant API anahtarı yönetimi |
| Webhooks | Webhook uç noktaları ve teslimat logları |
| Sectors | Sektör/kategori tanımları |
| Templates | Mail/SMS şablon yönetimi |
| Mail & SMS History | Gönderim geçmişi izleme |
| Audit Logs | Denetim kayıtları |
| Error Logs / Diagnostics | Hata ve sistem tanılama |
| Jobs | Arka plan iş kuyruğu izleme |
| Backup | Yedekleme yönetimi |
| Users | Kullanıcı yönetimi |
| Theme / System Settings | Marka/tema ve sistem geneli ayarlar |
| Demo Requests | Gelen demo talepleri |

---

## 🛠️ Teknoloji Yığını

| Katman | Teknoloji |
|---|---|
| **Framework** | ASP.NET Core MVC (.NET 8.0) |
| **Dil** | C# |
| **ORM** | Entity Framework Core 8 (Code-First + Migrations) |
| **Veritabanı** | Microsoft SQL Server |
| **Kimlik Doğrulama** | Session tabanlı (rol & tenant bağlamlı) |
| **Veri Şifreleme** | ASP.NET Core Data Protection |
| **Ödeme** | Iyzico (Iyzipay SDK) |
| **E-posta** | MailKit (SMTP) |
| **SMS** | Çoklu sağlayıcı mimarisi (İleti Merkezi, Mutlucell, Netgsm, NTS GSM, Verimor) |
| **Harici API** | Google Places API |
| **Frontend** | Razor Views (`.cshtml`), Bootstrap 5, Tabler Icons, jQuery |
| **Landing Page** | Tailwind CSS (bağımsız layout) |
| **Arka Plan İşlemleri** | `IHostedService` tabanlı worker'lar (Email Discovery, Save Job, Communication Job) |
| **Mimari** | Multi-tenant MVC + Areas pattern (SuperAdmin izole alan) |

---

## 🏗️ Mimari & Proje Yapısı

```
FirmaRadar/
├── Controllers/                  # Tenant tarafı (uygulama içi) controller'lar
│   ├── SearchController.cs             # Google Places firma arama
│   ├── LeadsController.cs              # Lead (firma) CRUD & yönetimi
│   ├── EmailDiscoveryController.cs     # E-posta keşif tetikleme/izleme
│   ├── MailController.cs / MailSettingsController.cs / MailTemplatesController.cs
│   ├── SmsController.cs / SmsSettingsController.cs
│   ├── BillingController.cs            # Iyzico ödeme & abonelik akışı
│   ├── AccountController.cs            # Kayıt / giriş / şifre işlemleri
│   ├── SettingsController.cs           # Tenant ayarları
│   ├── WebhookController.cs            # Tenant webhook yönetimi
│   ├── LandingController.cs            # Pazarlama/landing sayfası
│   ├── Api/V1Controller.cs             # Harici REST API (API key ile korumalı)
│   └── ...
│
├── Areas/SuperAdmin/              # Platform yönetim alanı (izole layout & yetki)
│   ├── Controllers/                    # Tenants, Plans, Integrations, ApiKeys, Webhooks, ...
│   └── Views/                          # SuperAdmin'e özel görünümler
│
├── Models/                        # Entity & domain modelleri
│   ├── Tenant.cs, Lead.cs, SubscriptionPlan.cs, TenantSubscription.cs
│   ├── SystemApiKey.cs, Webhook.cs, Integration.cs
│   ├── MailTemplate.cs, SmsTemplate.cs, EmailLog.cs, SmsLog.cs
│   ├── PaymentTransaction.cs, Promo.cs, AuditLog.cs, AppErrorLog.cs, BackupRecord.cs
│   └── ViewModels/
│
├── Services/                      # İş mantığı & entegrasyon servisleri
│   ├── GooglePlacesService.cs, EmailDiscoveryService.cs, EmailDiscoveryWorker.cs
│   ├── EmailService.cs, TemplateRenderService.cs
│   ├── Sms/ (ISmsProvider, SmsProviderFactory, sağlayıcı implementasyonları)
│   ├── IyzicoPaymentService.cs, PromoCodeService.cs, LimitService.cs
│   ├── CredentialEncryptionService.cs, AuditLogService.cs
│   ├── SystemApiKeyService.cs, IntegrationService.cs, WebhookService.cs
│   ├── SystemSettingService.cs
│   └── SaveJobWorker.cs, CommunicationJobWorker.cs   # Arka plan kuyruk işleyicileri
│
├── Middleware/
│   └── ApiKeyAuthMiddleware.cs         # REST API için API-Key tabanlı kimlik doğrulama
│
├── Filters/
│   ├── RequireLoginFilter.cs           # Global oturum zorunluluğu
│   └── TrialExpiredFilter.cs           # Deneme süresi kontrolü
│
├── Helpers/
│   ├── SectorCategories.cs / SectorOptions.cs
│   ├── LeadStatuses.cs, PasswordHelper.cs
│
├── Data/
│   └── AppDbContext.cs
│
├── Migrations/                    # EF Core şema geçmişi
├── Views/                         # Tenant tarafı Razor görünümleri
└── Program.cs                     # DI, middleware pipeline, idempotent SQL Guard'lar
```

### 🔄 Mimari Notlar
- **Tenant izolasyonu**, oturum (session) üzerinden taşınan `TenantId` bilgisiyle sağlanır; veri sorguları bu bağlama göre filtrelenir.
- **SuperAdmin alanı**, ASP.NET Core **Areas** yapısı ile ana uygulamadan mimari olarak ayrılmıştır; kendi layout, controller ve yetkilendirme kurallarına sahiptir.
- **SMS sağlayıcı katmanı**, `ISmsProvider` arayüzü ve `SmsProviderFactory` ile **Strategy/Factory Pattern** kullanılarak sağlayıcı bağımsız hale getirilmiştir — yeni bir SMS sağlayıcısı eklemek mevcut kodu değiştirmeden mümkündür.
- **Şema değişiklikleri**, ortam kısıtları nedeniyle EF Core migration'larına ek olarak `Program.cs` içinde **idempotent SQL Guard** (`IF NOT EXISTS ... ALTER TABLE`) blokları ile de güvence altına alınmıştır.
- **Arka plan işleri** (`IHostedService`), e-posta keşfi, lead kaydetme ve toplu iletişim gönderimi gibi uzun süren işlemleri istek-yanıt döngüsünün dışına taşıyarak kullanıcı deneyimini korur.

---

## 🗄️ Veritabanı Şeması (Özet)

| Kategori | Varlıklar |
|---|---|
| **Kiracı & Kullanıcı** | `Tenant`, `AppUser`, `PasswordResetToken`, `PhoneVerificationCode` |
| **Lead & Arama** | `Lead`, `PlaceResult`, `SaveJob`, `SektorOption` |
| **Abonelik & Ödeme** | `SubscriptionPlan`, `TenantSubscription`, `SubscriptionOrder`, `PaymentTransaction`, `Promo` |
| **İletişim** | `MailTemplate`, `SmsTemplate`, `EmailLog`, `SmsLog`, `CommunicationJob`, `TenantMailSetting`, `TenantSmsSetting`, `TenantMailTemplatePreference` |
| **Entegrasyon & API** | `SystemApiKey`, `WebhookEndpoint`, `WebhookLog`, `IntegrationProviderDefinition`, `IntegrationSettingDefinition`, `IntegrationSettingValue` |
| **Sistem & Denetim** | `AuditLog`, `AppErrorLog`, `SystemSetting`, `BackupRecord`, `DemoRequest` |

---

## 🌐 Genel Bakış: REST API

`Controllers/Api/V1Controller.cs` üzerinden sunulan, **API Key** ile kimlik doğrulanan tenant bazlı harici erişim katmanı:

```
GET  /api/v1/status        → Tenant bilgisi, paket, kullanım limitleri
GET  /api/v1/leads         → Sayfalanmış, aranabilir/filtrelenebilir lead listesi
```

Kimlik doğrulama, `Middleware/ApiKeyAuthMiddleware.cs` içinde işlenir; her anahtar **SHA-256 hash** olarak saklanır, isteğe bağlı **rate limit**, **IP kısıtlaması** ve **scope** (yetki: read/write/webhook) tanımlanabilir.

---

## 🚀 Kurulum

### Ön Gereksinimler
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- SQL Server / SQL Server Express
- Google Places API anahtarı
- (Opsiyonel) Iyzico Sandbox hesabı, SMTP bilgileri, bir SMS sağlayıcı hesabı

### Adımlar

**1. Depoyu klonlayın**
```bash
git clone https://github.com/MelikCvk/FirmaRadar.git
cd FirmaRadar/FirmaRadar
```

**2. Yapılandırmayı ayarlayın**

> ⚠️ **Önemli:** `appsettings.json` içindeki `ConnectionStrings`, `GoogleApi:ApiKey` ve `Iyzico` alanları **gerçek/gizli değerler içermemelidir.** Proje **[.NET User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)** kullanacak şekilde yapılandırılmıştır (`UserSecretsId` tanımlıdır). Kendi ortamınızda:
> ```bash
> dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=...;Database=...;"
> dotnet user-secrets set "GoogleApi:ApiKey" "KENDI_API_ANAHTARINIZ"
> dotnet user-secrets set "Iyzico:ApiKey" "..."
> dotnet user-secrets set "Iyzico:SecretKey" "..."
> ```
> şeklinde tanımlayın; bu değerleri `appsettings.json`'a **asla commit etmeyin.**

**3. Veritabanını oluşturun**
```bash
dotnet ef database update
```
Uygulama ayrıca `Program.cs` içinde başlangıçta idempotent SQL Guard'lar çalıştırarak eksik şema öğelerini otomatik tamamlar.

**4. Uygulamayı çalıştırın**
```bash
dotnet run
```

**5. Tarayıcıda açın**
- Genel/Landing sayfa: `https://localhost:{port}/`
- SuperAdmin paneli: `https://localhost:{port}/SuperAdmin`

---

## 🔒 Güvenlik Notları

- ⚠️ **Gizli anahtarlar kaynak kodda tutulmamalıdır.** Bu proje `UserSecretsId` ile User Secrets kullanımına hazır durumdadır; `appsettings.json` içine gerçek API anahtarı / ödeme anahtarı / bağlantı dizesi **eklenmemeli**, mevcutsa derhal **iptal edilip (rotate)** ortam değişkenlerine veya bir secret manager'a (Azure Key Vault, User Secrets, vb.) taşınmalıdır.
- Hassas alanlar (`WebhookEndpoint.Secret`, entegrasyon kimlik bilgileri vb.) `CredentialEncryptionService` aracılığıyla **Data Protection** ile şifrelenerek saklanır.
- `AuditLog` kayıtlarında `password`, `secret`, `apikey`, `token` içeren alanlar otomatik olarak maskelenir.
- API anahtarları düz metin değil, **SHA-256 hash** olarak saklanır; yalnızca anahtarın ön eki (`fr_live_...`) arayüzde gösterilir.
- Üretime almadan önce `Iyzico` yapılandırmasının **Sandbox'tan Live ortama** geçirildiğinden ve `CallbackUrl`'in gerçek alan adına güncellendiğinden emin olun.

---

## 📄 Lisans

Bu depoda henüz bir lisans dosyası bulunmamaktadır. Kullanım koşulları için proje sahibiyle iletişime geçiniz.

---

<div align="center">

Geliştirilme amacı: **çok kiracılı SaaS mimarisi öğrenme & portföy projesi**

⭐ Projeyi beğendiyseniz bir yıldız bırakmayı unutmayın!

</div>
