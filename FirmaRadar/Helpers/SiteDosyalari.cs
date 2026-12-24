using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using FirmaRadar.Services;

namespace FirmaRadar.Helpers
{
    /// <summary>Panel ayarlarından üretilen dosyalar: marka görselleri, uygulama bildirimi, robots.txt ve site haritası.</summary>
    public static class SiteDosyalari
    {
        public static void MapSiteDosyalari(this IEndpointRouteBuilder uygulama)
        {
            uygulama.MapGet("/marka/{dosya}", (string dosya, Marka marka, HttpContext c) =>
            {
                if (marka.DiskYolu(dosya) is not { } yol) return Results.NotFound();
                // Adres sürüm taşır; logo değişince adres de değişir
                c.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
                return Results.File(yol, "image/png");
            });

            uygulama.MapGet("/firmaradar.webmanifest", (Marka marka) => Results.Text(JsonSerializer.Serialize(new
            {
                id = "/panel",
                name = marka.Ad,
                short_name = marka.Ad,
                description = marka.Slogan,
                lang = "tr",
                start_url = "/panel?kaynak=uygulama",
                scope = "/",
                display = "standalone",
                orientation = "any",
                background_color = "#10151c",
                theme_color = "#10151c",
                icons = new[]
                {
                    new { src = marka.Adres("firmaradar-192.png"), sizes = "192x192", type = "image/png", purpose = "any" },
                    new { src = marka.Adres("firmaradar-512.png"), sizes = "512x512", type = "image/png", purpose = "any" },
                    new { src = marka.Adres("firmaradar-maskable.png"), sizes = "512x512", type = "image/png", purpose = "maskable" }
                }
            }), "application/manifest+json", Encoding.UTF8));

            uygulama.MapGet("/robots.txt", (HttpContext c, UnsubscribeLinks links) => Results.Text($"""
                User-agent: *
                Disallow: /panel
                Disallow: /firmalar
                Disallow: /yonetim
                Disallow: /paketim
                Disallow: /ayarlar
                Disallow: /ileti-iptal

                Sitemap: {links.SiteUrl(c.Request)}/sitemap.xml

                """, "text/plain", Encoding.UTF8));

            uygulama.MapGet("/sitemap.xml", (HttpContext c, UnsubscribeLinks links, SiteSettings ayar) =>
            {
                XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
                var kok = links.SiteUrl(c.Request);
                string[] sayfalar = ["/", "/iletisim", .. Konular.Liste.Select(x => "/konu/" + x.Adres), .. ayar.RegistrationOpen ? ["/kayit"] : Array.Empty<string>(), "/gizlilik", "/kullanim-sartlari", "/satis-ve-iade"];
                var xml = new XElement(ns + "urlset", sayfalar.Select(x => new XElement(ns + "url", new XElement(ns + "loc", kok + x))));
                return Results.Text("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml, "application/xml", Encoding.UTF8);
            });
        }
    }
}
