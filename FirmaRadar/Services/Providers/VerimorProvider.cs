using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using System.Text;
using System.Text.Json;

namespace FirmaRadar.Services.Sms.Providers
{
    /// <summary>
    /// Verimor JSON API v2
    /// Başarı: HTTP 200 (2xx). Hata: HTTP 4xx/5xx veya JSON'da "error" alanı.
    /// </summary>
    public class VerimorProvider : ISmsProvider
    {
        private readonly HttpClient _httpClient;

        public VerimorProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<SmsResult> SendAsync(TenantSmsSetting setting, string phone, string message)
        {
            var requestBody = new
            {
                username = setting.Username,
                password = setting.Password,
                source_addr = setting.Header,
                messages = new[]
                {
                    new
                    {
                        msg = message,
                        dest = "90" + phone
                    }
                }
            };

            try
            {
                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync("https://sms.verimor.com.tr/v2/send.json", content);
                var result = await response.Content.ReadAsStringAsync();

                bool isSuccess = response.IsSuccessStatusCode;

                // Ek kontrol: JSON'da "error" alanı var mı?
                if (isSuccess && !string.IsNullOrWhiteSpace(result))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(result);
                        if (doc.RootElement.TryGetProperty("error", out _))
                            isSuccess = false;
                    }
                    catch { /* JSON değilse HTTP status'a güven */ }
                }

                return new SmsResult
                {
                    IsSuccess = isSuccess,
                    Message = isSuccess ? "SMS gönderildi." : $"Verimor hata: {result}",
                    RawResponse = result
                };
            }
            catch (Exception ex)
            {
                return new SmsResult { IsSuccess = false, Message = ex.Message, RawResponse = ex.Message };
            }
        }
    }
}
