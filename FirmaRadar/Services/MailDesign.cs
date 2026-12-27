using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using FirmaRadar.Helpers;
using FirmaRadar.Models;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Tasarımlı mail: üstte logo, renkli başlık alanı, isteğe bağlı görsel, metin, "- " ile başlayan satırlardan işaretli liste ve düğme.
    /// Mail programları stil dosyası ve yeni CSS okumadığı için tablo ve satır içi stille yazılır.
    /// </summary>
    public static class MailDesign
    {
        private const string Font = "font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

        /// <summary>Tek başına duran "Yazı: https://adres" satırı maile düğme olarak girer.</summary>
        private static readonly Regex ButtonLine = new(@"^(?!- )(?<yazi>[^\n:|]{2,60}?)[ \t]*[:|][ \t]*(?<adres>https?://\S+)[ \t]*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        private static readonly Regex Address = new(@"https?://[^\s<]+", RegexOptions.CultureInvariant);

        private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

        /// <summary>Metni güvenli HTML'e çevirir; içindeki adresler tıklanır.</summary>
        private static string Linked(string text, string color) => Address.Replace(E(text), m =>
        {
            var url = m.Value.TrimEnd('.', ',', ')', ';', '!', '?');
            return $"""<a href="{url}" target="_blank" style="color:{color}">{url}</a>{m.Value[url.Length..]}""";
        }).Replace("\n", "<br>\n");

        /// <summary>"Özellik: açıklama" maddesinde açıklama alt satıra, normal kalınlıkta yazılır.</summary>
        private static string Item(string text) =>
            text.IndexOf(": ", StringComparison.Ordinal) is > 1 and <= 45 and var i
                ? $"""{E(text[..i])}<br><span style="font-weight:400;font-size:15px;color:#4a5663">{E(text[(i + 2)..].Trim())}</span>"""
                : E(text);

        private static string ButtonHtml(string text, string url, string color, bool filled)
        {
            var whatsApp = url.StartsWith("https://wa.me/", StringComparison.Ordinal);
            if (whatsApp) (color, filled) = ("#0F7A43", true);
            var (back, fore) = filled ? (color, "#ffffff") : ("#ffffff", color);
            return $"""<table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 14px"><tr><td bgcolor="{back}" style="border-radius:10px;background:{back};border:2px solid {color}"><a href="{E(url)}" target="_blank" style="display:inline-block;padding:13px 26px;{Font};font-size:16px;font-weight:700;color:{fore};text-decoration:none">{E(text)}</a></td></tr></table>""";
        }

        /// <summary>{WhatsApp} yerine site ayarındaki numaranın bağlantısı yazılır; numara yoksa o satır maile hiç girmez.</summary>
        public static string FillWhatsApp(string body, string? link) => !body.Contains("{WhatsApp}", StringComparison.Ordinal) ? body
            : link != null ? body.Replace("{WhatsApp}", link)
            : Regex.Replace(body, @"^.*\{WhatsApp\}.*(\r?\n){0,2}", "", RegexOptions.Multiline);

        /// <summary>Tasarımsız mail: düz metin, tıklanır adresler ve düğmeler. HTML yazılmışsa olduğu gibi kalır.</summary>
        public static string Plain(string body)
        {
            if (Text.IsHtml(body)) return body;
            var html = new StringBuilder();
            var last = 0;
            body = body.Replace("\r\n", "\n");
            foreach (Match m in ButtonLine.Matches(body))
            {
                html.Append(Linked(body[last..m.Index].TrimEnd('\n'), "#0F6E56")).Append(m.Index > 0 ? "<br><br>" : "");
                html.Append(ButtonHtml(m.Groups["yazi"].Value.Trim(), m.Groups["adres"].Value, "#0F6E56", true));
                last = Math.Min(body.Length, m.Index + m.Length + 1);
            }
            return html.Append(Linked(body[last..].TrimStart(last > 0 ? '\n' : '\0'), "#0F6E56")).ToString();
        }

        public static string Color(string? color) => Regex.IsMatch(color ?? "", "^#[0-9a-fA-F]{6}$") ? color! : "#0F6E56";

        /// <summary>Site içindeki görsel ("/mail/x.png") tam adrese çevrilir; https olmayan adres kullanılmaz.</summary>
        private static string? Url(string? url, string siteUrl) =>
            string.IsNullOrWhiteSpace(url) ? null
            : Regex.IsMatch(url, "^/mail/[a-z0-9-]+\\.(png|jpg)$") ? siteUrl.TrimEnd('/') + url
            : Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && u.Scheme == "https" ? u.AbsoluteUri : null;

        public static string Render(MailTemplate t, string heading, string body, string sender, string siteUrl)
        {
            var color = Color(t.Color);
            var html = new StringBuilder();

            html.Append($"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background:#eef1f4"><tr><td align="center" style="padding:24px 12px">
                <table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0" style="width:100%;max-width:600px;background:#ffffff;border-radius:14px;overflow:hidden;{Font}">
                <tr><td bgcolor="{color}" style="background:{color};padding:32px 32px 34px">
                <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>
                """);

            if (Url(t.LogoUrl, siteUrl) is { } logo)
                html.Append($"""<td style="padding-right:12px"><img src="{E(logo)}" width="48" height="48" alt="" style="display:block;width:48px;height:48px;border-radius:11px;border:0"></td>""");

            html.Append($"""
                <td style="{Font};font-size:18px;font-weight:700;color:#ffffff">{E(string.IsNullOrWhiteSpace(t.BrandName) ? sender : t.BrandName)}</td></tr></table>
                <h1 style="margin:26px 0 0;{Font};font-size:30px;line-height:1.2;font-weight:800;letter-spacing:-.5px;color:#ffffff">{E(heading)}</h1>
                </td></tr>
                """);

            if (Url(t.ImageUrl, siteUrl) is { } image)
                html.Append($"""<tr><td><img src="{E(image)}" width="600" alt="" style="display:block;width:100%;max-width:600px;height:auto;border:0"></td></tr>""");

            html.Append("""<tr><td style="padding:30px 32px 34px">""");

            // Düğme listenin hemen altına, liste yoksa metnin sonuna bir kez konur
            var buttonDone = false;
            void Button()
            {
                if (buttonDone) return;
                buttonDone = true;
                if (!string.IsNullOrWhiteSpace(t.ButtonText) && Text.SafeUrl(t.ButtonUrl) is var link and not "#")
                    html.Append(ButtonHtml(t.ButtonText, link, color, filled: true));
            }

            body = ButtonLine.Replace(body.Replace("\r\n", "\n"), "\n\n$0\n\n");
            var list = false;
            foreach (var block in Regex.Split(body.Trim(), "\n(?=- )|(?<=\n- [^\n]*)\n(?!- )|\n{2,}"))
            {
                var text = block.Trim();
                if (text == "") continue;

                if (text.StartsWith("- ", StringComparison.Ordinal))
                {
                    if (!list) html.Append("""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:4px 0 20px">""");
                    list = true;
                    html.Append($"""<tr><td width="30" valign="top" style="{Font};padding:7px 0;font-size:17px;line-height:1.5;font-weight:700;color:{color}">&#10003;</td><td style="{Font};padding:7px 0;font-size:16px;line-height:1.5;font-weight:600;color:#1b232d">{Item(text[2..])}</td></tr>""");
                    continue;
                }

                if (list)
                {
                    html.Append("</table>");
                    Button();
                }

                list = false;
                if (ButtonLine.Match(text) is { Success: true } b && b.Length == text.Length)
                {
                    Button(); // asıl düğme hep önce
                    html.Append(ButtonHtml(b.Groups["yazi"].Value.Trim(), b.Groups["adres"].Value, color, filled: false));
                    continue;
                }

                html.Append($"""<p style="margin:12px 0 16px;{Font};font-size:16px;line-height:1.6;color:#36414d">{Linked(text, color)}</p>""");
            }

            if (list) html.Append("</table>");
            Button();

            html.Append("</td></tr></table>\n</td></tr></table>");
            return html.ToString();
        }

        /// <summary>Tam sayfa: gövde ve altındaki "listeden çık" satırı.</summary>
        public static string Page(string content, string footer) => $"""
            <!DOCTYPE html>
            <html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="color-scheme" content="light"></head>
            <body style="margin:0;padding:0;background:#eef1f4">{content}
            <div style="max-width:560px;margin:0 auto;padding:0 20px 28px;text-align:center;{Font}">{footer}</div></body></html>
            """;

        /// <summary>Renk ve adresleri denetler; sorun varsa kullanıcıya gösterilecek metin.</summary>
        public static string? Validate(MailTemplate t)
        {
            if (!t.IsDesigned) return null;
            if (string.IsNullOrWhiteSpace(t.Heading)) return "Tasarımlı şablonda büyük başlık zorunludur.";
            if (Marka.BeyazKarsitlik(Color(t.Color)) < 4) return "Bu renk açık kalıyor; üstündeki beyaz yazı okunmaz. Daha koyu bir ton seçin.";
            if (string.IsNullOrWhiteSpace(t.ButtonText) != string.IsNullOrWhiteSpace(t.ButtonUrl)) return "Düğme için hem yazı hem adres girin ya da ikisini de boş bırakın.";
            if (!string.IsNullOrWhiteSpace(t.ButtonUrl) && Text.SafeUrl(t.ButtonUrl) == "#") return "Düğme adresi geçersiz.";
            if (!string.IsNullOrWhiteSpace(t.LogoUrl) && Url(t.LogoUrl, "https://x") == null) return "Logo adresi https:// ile başlamalı.";
            if (!string.IsNullOrWhiteSpace(t.ImageUrl) && Url(t.ImageUrl, "https://x") == null) return "Görsel adresi https:// ile başlamalı.";
            return null;
        }
    }
}
