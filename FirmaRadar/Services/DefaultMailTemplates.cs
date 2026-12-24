using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    public static class DefaultMailTemplates
    {
        public static MailTemplate[] All() =>
        [
            new MailTemplate
            {
                TemplateName = "İlk Tanıtım Maili",
                Subject = "{FirmaAdi} için iş geliştirme önerisi",
                Body = "Merhaba {FirmaAdi},\n\nFirmanızın dijital görünürlüğünü ve müşteri kazanım sürecini güçlendirebilecek çözümlerimiz hakkında size kısa bir bilgi vermek isteriz.\n\nAmacımız, işletmenizin daha fazla potansiyel müşteriye ulaşmasına ve satış süreçlerini daha düzenli yönetmesine yardımcı olmak.\n\nUygun olduğunuz bir zamanda kısa bir görüşme planlayabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true
            },
            new MailTemplate
            {
                TemplateName = "Randevu Talebi",
                Subject = "{FirmaAdi} için kısa görüşme talebi",
                Body = "Merhaba {FirmaAdi},\n\nFirmanız için uygun olabilecek çözümlerimizi kısaca anlatmak isteriz.\n\nGörüşmemiz yaklaşık 10-15 dakika sürecektir. Size uygun bir gün ve saat paylaşırsanız memnuniyetle planlama yapabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true
            },
            new MailTemplate
            {
                TemplateName = "Teklif Sonrası Takip",
                Subject = "{FirmaAdi} teklif süreci hakkında",
                Body = "Merhaba {FirmaAdi},\n\nDaha önce paylaştığımız teklif ve çözüm önerisiyle ilgili düşüncelerinizi öğrenmek isteriz.\n\nAklınıza takılan bir konu varsa memnuniyetle açıklayabiliriz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true
            },
            new MailTemplate
            {
                TemplateName = "Cevap Gelmeyen Lead Takibi",
                Subject = "{FirmaAdi} ile tekrar iletişime geçmek istedik",
                Body = "Merhaba {FirmaAdi},\n\nDaha önce sizinle iletişime geçmiştik. Yoğunluğunuzdan dolayı dönüş yapamamış olabilirsiniz.\n\nFirmanız için faydalı olabilecek çözüm önerilerimizi kısa bir görüşmede paylaşmak isteriz.\n\nUygun olduğunuzda bize dönüş yapabilirsiniz.\n\nİyi çalışmalar.",
                IsSystemTemplate = true
            },
            new MailTemplate
            {
                TemplateName = "Demo Daveti",
                Subject = "{FirmaAdi} için demo daveti",
                Body = "Merhaba {FirmaAdi},\n\nSize sunduğumuz çözümü daha net gösterebilmek için kısa bir demo gerçekleştirmek isteriz.\n\nDemo sırasında sistemin firmanıza nasıl katkı sağlayabileceğini örneklerle gösterebiliriz.\n\nUygun olduğunuz bir zamanı paylaşırsanız planlayalım.\n\nİyi çalışmalar.",
                IsSystemTemplate = true
            }
        ];
    }
}
