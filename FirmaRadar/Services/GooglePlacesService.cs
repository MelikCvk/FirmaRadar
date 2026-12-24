using FirmaRadar.Models;
using System.Text;
using System.Text.Json;

namespace FirmaRadar.Services
{
    /// <summary>Google isteği geri çevirdi. Reason yöneticiye gösterilir; müşteri görmez.</summary>
    public class GoogleSearchException(int status, string body) : HttpRequestException($"Google {status}: {body}")
    {
        public string Reason { get; } = Explain(status, body);

        private static string Explain(int status, string body)
        {
            bool Has(string s) => body.Contains(s, StringComparison.OrdinalIgnoreCase);
            if (Has("API_KEY_INVALID") || Has("API key not valid")) return "Google anahtarı geçersiz. Yönetim > Ayarlar'daki anahtarı Google Cloud'dan yeniden kopyalayın.";
            if (Has("BILLING_DISABLED") || Has("enable billing")) return "Google Cloud projesinde faturalandırma açık değil. Google Cloud > Faturalandırma bölümünden projeye bir ödeme hesabı bağlayın.";
            if (Has("SERVICE_DISABLED") || Has("has not been used in project")) return "Google Cloud projesinde \"Places API (New)\" açık değil. Google Cloud > API'ler ve Hizmetler > Kitaplık'tan açın, birkaç dakika sonra yeniden deneyin.";
            if (Has("API_KEY_SERVICE_BLOCKED")) return "Anahtarın API kısıtlaması \"Places API (New)\" için izin vermiyor. Google Cloud > Kimlik Bilgileri'nde anahtarın API kısıtlamasına ekleyin.";
            if (Has("API_KEY_IP_ADDRESS_BLOCKED")) return "Anahtarın IP kısıtlaması bu sunucuya izin vermiyor. Google Cloud > Kimlik Bilgileri'nde sunucunun IP adresini ekleyin.";
            if (Has("API_KEY_HTTP_REFERRER_BLOCKED") || Has("referer")) return "Anahtar yalnızca web sitesi (HTTP yönlendiren) için kısıtlanmış. Arama sunucudan yapılır; uygulama kısıtlamasını \"Yok\" ya da \"IP adresleri\" yapın.";
            if (status == 429 || Has("RESOURCE_EXHAUSTED")) return "Google arama kotası doldu. Google Cloud > Kotalar bölümüne bakın.";
            if (Has("CONSUMER_SUSPENDED") || Has("has been suspended")) return "Google bu anahtarı ya da projeyi askıya almış. Google Cloud'daki uyarıya bakın; yeni bir anahtar oluşturup Yönetim > Ayarlar'a girin." + Detail(body);
            if (Has("CONSUMER_INVALID")) return "Anahtarın bağlı olduğu Google Cloud projesi silinmiş ya da kapalı. Etkin bir projeden yeni anahtar alın." + Detail(body);
            return $"Google isteği geri çevirdi (kod {status})." + Detail(body);
        }

        /// <summary>Google'ın kendi açıklaması ve neden kodu; içinde anahtar geçerse gizlenir.</summary>
        private static string Detail(string body)
        {
            var text = "";
            try
            {
                using var doc = JsonDocument.Parse(body);
                var error = doc.RootElement.GetProperty("error");
                text = error.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
                if (error.TryGetProperty("details", out var details))
                    foreach (var d in details.EnumerateArray())
                        if (d.TryGetProperty("reason", out var r)) { text += $" [{r.GetString()}]"; break; }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                text = System.Text.RegularExpressions.Regex.Replace(body, @"<(style|script)[\s\S]*?</\1>|<[^>]+>|\s+", " ").Trim();
            }

            text = System.Text.RegularExpressions.Regex.Replace(text, @"AIza[\w-]+", "AIza…");
            return text == "" ? "" : " Google'ın açıklaması: " + Helpers.Text.Cut(text, 400);
        }
    }

    /// <summary>Sitenin aylık Google sınırı doldu; istek hiç gönderilmedi.</summary>
    public class GoogleQuotaException() : HttpRequestException("Aylık Google sınırı doldu");

    public class GooglePlacesService
    {
        private readonly HttpClient _httpClient;
        private readonly SiteSettings _settings;
        private readonly GoogleQuota _quota;

        public GooglePlacesService(HttpClient httpClient, SiteSettings settings, GoogleQuota quota)
        {
            _quota = quota;
            _httpClient = httpClient;
            _settings = settings;
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.GoogleKey);

        /// <summary>Google bir sayfada 20, bir arama için en çok 3 sayfa verir.</summary>
        public const int PageSize = 20, MaxPages = 3;

        /// <summary>Sayfaları sırayla ister. Pages: Google'a yapılan (ücretli) istek sayısı.</summary>
        public async Task<(List<PlaceResult> Results, int Pages)> SearchPlacesAsync(
            string country,
            string? city,
            string? district,
            string? neighborhood,
            string? sector,
            int maxResults = PageSize,
            int maxPages = 1,
            bool customer = false)
        {
            var apiKey = _settings.GoogleKey;

            if (string.IsNullOrWhiteSpace(country))
                throw new ArgumentException("Ülke bilgisi zorunludur.", nameof(country));

            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(sector))
                parts.Add(sector.Trim());

            if (!string.IsNullOrWhiteSpace(neighborhood))
                parts.Add(neighborhood.Trim());

            if (!string.IsNullOrWhiteSpace(district))
                parts.Add(district.Trim());

            if (!string.IsNullOrWhiteSpace(city))
                parts.Add(city.Trim());

            parts.Add(country.Trim());

            var query = string.Join(" ", parts);

            var list = new List<PlaceResult>();
            string? token = null;
            var pages = 0;

            do
            {
                try { token = await ReadPageAsync(apiKey, query, maxResults, token, list, customer); }
                catch (Exception ex) when (pages > 0 && ex is (HttpRequestException or TaskCanceledException or JsonException)) { break; } // eldeki sayfalar kaybolmasın
                pages++;
            }
            while (token != null && pages < maxPages);

            return (list, pages);
        }

        private async Task<string?> ReadPageAsync(string apiKey, string query, int pageSize, string? token, List<PlaceResult> list, bool customer)
        {
            var requestBody = new Dictionary<string, object> { ["textQuery"] = query, ["languageCode"] = "tr", ["pageSize"] = pageSize };
            if (token != null) requestBody["pageToken"] = token;

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://places.googleapis.com/v1/places:searchText"
            );

            request.Headers.Add("X-Goog-Api-Key", apiKey);
            request.Headers.Add(
                "X-Goog-FieldMask",
                "nextPageToken,places.id,places.displayName,places.formattedAddress,places.nationalPhoneNumber,places.websiteUri,places.googleMapsUri,places.rating,places.userRatingCount"
            );

            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            if (!await _quota.TryUseAsync(customer))
                throw new GoogleQuotaException();

            using var response = await _httpClient.SendAsync(request);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                await _quota.ReturnAsync(customer);
                throw new GoogleSearchException((int)response.StatusCode, json);
            }

            using var doc = JsonDocument.Parse(json);
            var next = doc.RootElement.TryGetProperty("nextPageToken", out var t) && t.GetString() is { Length: > 0 } value ? value : null;

            if (!doc.RootElement.TryGetProperty("places", out var places))
                return null;

            foreach (var place in places.EnumerateArray())
            {
                var item = new PlaceResult();

                if (place.TryGetProperty("id", out var id))
                    item.PlaceId = id.GetString();

                if (place.TryGetProperty("displayName", out var displayName) &&
                    displayName.TryGetProperty("text", out var displayText))
                    item.CompanyName = displayText.GetString();

                if (place.TryGetProperty("formattedAddress", out var address))
                    item.Address = address.GetString();

                if (place.TryGetProperty("nationalPhoneNumber", out var phone))
                    item.Phone = phone.GetString();

                if (place.TryGetProperty("websiteUri", out var website))
                    item.Website = website.GetString();

                if (place.TryGetProperty("googleMapsUri", out var map))
                    item.GoogleMapsUrl = map.GetString();

                if (place.TryGetProperty("rating", out var rating))
                    item.Rating = rating.GetDecimal();

                if (place.TryGetProperty("userRatingCount", out var count))
                    item.ReviewCount = count.GetInt32();

                list.Add(item);
            }

            return next;
        }
    }
}