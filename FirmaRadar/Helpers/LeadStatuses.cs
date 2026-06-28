namespace FirmaRadar.Helpers
{
    public static class LeadStatuses
    {
        public static List<string> All => new()
        {
            "Yeni",
            "Mail Atıldı",
            "SMS Gönderildi",
            "Aranacak",
            "Görüşüldü",
            "Teklif Gönderildi",
            "Müşteri Oldu",
            "İlgilenmedi"
        };

        public static string BadgeClass(string? status)
        {
            return status switch
            {
                "Yeni" => "fr-status-new",
                "Mail Atıldı" => "fr-status-mail",
                "SMS Gönderildi" => "fr-status-sms",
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