namespace FirmaRadar.Models
{
    public class PlaceResult
    {
        public string? PlaceId { get; set; }
        public string? CompanyName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Website { get; set; }
        public string? Address { get; set; }
        public string? GoogleMapsUrl { get; set; }
        public decimal? Rating { get; set; }
        public int? ReviewCount { get; set; }
        public string? SearchSector { get; set; }
        public string? SearchDistrict { get; set; }
    }
}