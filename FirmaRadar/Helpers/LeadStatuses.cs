using FirmaRadar.Models;

namespace FirmaRadar.Helpers
{
    public static class LeadStatuses
    {
        public static List<string> All => new()
        {
            "Yeni",
            "Mail Atıldı",
            "SMS Gönderildi",
            "WhatsApp Yazıldı",
            "Aranacak",
            "Görüşüldü",
            "Teklif Gönderildi",
            "Müşteri Oldu",
            "İlgilenmedi"
        };

        /// <summary>İleti gönderilince durumu ilerletir; "Müşteri Oldu" gibi ileri bir durumu geri çevirmez.</summary>
        public static void MarkContacted(Lead lead, string status)
        {
            if (lead.Status is "Yeni" or "Mail Atıldı" or "SMS Gönderildi" or "WhatsApp Yazıldı")
                lead.Status = status;

            lead.UpdatedAt = DateTime.Now;
        }

        public static string BadgeClass(string? status)
        {
            return status switch
            {
                "Yeni" => "fr-status-new",
                "Mail Atıldı" => "fr-status-mail",
                "SMS Gönderildi" => "fr-status-sms",
                "WhatsApp Yazıldı" => "fr-status-whatsapp",
                "Aranacak" => "fr-status-call",
                "Görüşüldü" => "fr-status-meeting",
                "Teklif Gönderildi" => "fr-status-offer",
                "Müşteri Oldu" => "fr-status-customer",
                "İlgilenmedi" => "fr-status-lost",
                _ => "fr-status-default"
            };
        }
    }
}