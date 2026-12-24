using FirmaRadar.Models;
using System.Text;
using System.Text.Json;

namespace FirmaRadar.Services
{
    public class GooglePlacesService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        public GooglePlacesService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_configuration["GoogleApi:ApiKey"]);

        public async Task<List<PlaceResult>> SearchPlacesAsync(
            string country,
            string? city,
            string? district,
            string? neighborhood,
            string? sector)
        {
            var apiKey = _configuration["GoogleApi:ApiKey"];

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

            var requestBody = new
            {
                textQuery = query,
                languageCode = "tr",
                maxResultCount = 20
            };

            var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://places.googleapis.com/v1/places:searchText"
            );

            request.Headers.Add("X-Goog-Api-Key", apiKey);
            request.Headers.Add(
                "X-Goog-FieldMask",
                "places.id,places.displayName,places.formattedAddress,places.nationalPhoneNumber,places.websiteUri,places.googleMapsUri,places.rating,places.userRatingCount"
            );

            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.SendAsync(request);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Google {(int)response.StatusCode}: {json}");

            using var doc = JsonDocument.Parse(json);
            var list = new List<PlaceResult>();

            if (!doc.RootElement.TryGetProperty("places", out var places))
                return list;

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

            return list;
        }
    }
}