namespace FirmaRadar.Helpers
{
    public static class EmailStatuses
    {
        public const string Queued = "Queued";
        public const string Found = "Found";
        public const string NotFound = "NotFound";
        public const string Error = "Error";

        public static string? Label(string? status) => status switch
        {
            Queued => "E-posta aranıyor",
            NotFound => "E-posta bulunamadı",
            Error => "Siteye ulaşılamadı",
            _ => null
        };
    }
}
