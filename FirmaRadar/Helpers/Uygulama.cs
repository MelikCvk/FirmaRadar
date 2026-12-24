namespace FirmaRadar.Helpers
{
    /// <summary>Ana ekrana eklenen uygulamanın iPhone ve iPad açılış görselleri; her cihaz yalnızca kendi boyutundakini indirir.</summary>
    public static class Uygulama
    {
        private static readonly (int G, int Y, int Oran)[] Iphone =
            [(440, 956, 3), (420, 912, 3), (402, 874, 3), (430, 932, 3), (393, 852, 3), (428, 926, 3), (390, 844, 3), (375, 812, 3), (414, 896, 3), (414, 896, 2), (414, 736, 3), (375, 667, 2), (320, 568, 2)];

        private static readonly (int G, int Y, int Oran)[] Ipad =
            [(1032, 1376, 2), (1024, 1366, 2), (834, 1210, 2), (834, 1194, 2), (834, 1112, 2), (820, 1180, 2), (810, 1080, 2), (768, 1024, 2), (744, 1133, 2)];

        public static readonly (string Medya, string Adres)[] AcilisGorselleri =
        [
            .. Iphone.Select(x => Satir(x, false)),
            .. Ipad.SelectMany(x => new[] { Satir(x, false), Satir(x, true) })
        ];

        private static (string, string) Satir((int G, int Y, int Oran) c, bool yatay)
        {
            var (g, y) = yatay ? (c.Y, c.G) : (c.G, c.Y);
            return ($"(device-width: {c.G}px) and (device-height: {c.Y}px) and (-webkit-device-pixel-ratio: {c.Oran}) and (orientation: {(yatay ? "landscape" : "portrait")})",
                $"/uygulama/acilis/firmaradar-{g * c.Oran}x{y * c.Oran}.png");
        }
    }
}
