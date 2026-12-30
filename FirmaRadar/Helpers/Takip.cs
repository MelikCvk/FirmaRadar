using FirmaRadar.Models;

namespace FirmaRadar.Helpers
{
    /// <summary>
    /// "Bugün" listesinin kuralları. İlk mesajdan 3 gün sonra cevap gelmediyse firma bir kez hatırlatmaya düşer;
    /// elle verilen gün ise her zaman aramadır (durum "Aranacak" olur). Hiçbir şey kendiliğinden gönderilmez.
    /// </summary>
    public static class Takip
    {
        public const int HatirlatmaGunu = 3;

        /// <summary>Firmalarım'dan ve panelden bir seferde taşınabilen en çok firma.</summary>
        public const int EnCok = 30;

        private static IQueryable<Lead> Acik(IQueryable<Lead> firmalar) =>
            firmalar.Where(x => x.UnsubscribedAt == null && x.Status != "Müşteri Oldu" && x.Status != "İlgilenmedi");

        public static IQueryable<Lead> Hatirlatilacaklar(IQueryable<Lead> firmalar)
        {
            var yarin = DateTime.Today.AddDays(1);
            return Acik(firmalar).Where(x => x.FollowUpAt < yarin && (x.Status == "Mail Atıldı" || x.Status == "SMS Gönderildi" || x.Status == "WhatsApp Yazıldı"));
        }

        public static IQueryable<Lead> Aranacaklar(IQueryable<Lead> firmalar)
        {
            var yarin = DateTime.Today.AddDays(1);
            return Acik(firmalar).Where(x => x.Status == "Aranacak" && x.FollowUpAt == null ||
                x.FollowUpAt < yarin && x.Status != "Mail Atıldı" && x.Status != "SMS Gönderildi" && x.Status != "WhatsApp Yazıldı");
        }

        /// <summary>Adresteki "1,2,3" listesini okur; bozuk parçalar atlanır.</summary>
        public static List<int> Secilenler(string? firmalar) => (firmalar ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var id) ? id : 0).Where(x => x > 0).Distinct().Take(EnCok).ToList();
    }
}
