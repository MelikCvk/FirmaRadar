namespace FirmaRadar.Models
{
    public class SectorOption
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Category { get; set; }

        public bool IsActive { get; set; } = true;

        public int SortOrder { get; set; } = 0;
    }
}