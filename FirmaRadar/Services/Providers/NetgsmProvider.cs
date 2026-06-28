using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using System.Net;

namespace FirmaRadar.Services.Sms.Providers
{
    /// <summary>
    /// Netgsm GET API
    /// Başarı: response 00 veya 01 ile başlar.
    /// Hata kodları: 20, 30, 40, 50, 60, 70 — bunların hepsi hata.
    /// </summary>
    public class NetgsmProvider : ISmsProvider
    {
        private readonly HttpClient _httpClient;

        public NetgsmProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<SmsResult> SendAsync(TenantSmsSetting setting, string phone, string message)
        {
            var url =
                "https://api.netgsm.com.tr/sms/send/get/?" +
                $"usercode={WebUtility.UrlEncode(setting.Username)}" +
                $"&password={WebUtility.UrlEncode(setting.Password)}" +
                $"&gsmno={WebUtility.UrlEncode(phone)}" +
                $"&message={WebUtility.UrlEncode(message)}" +
                $"&msgheader={WebUtility.UrlEncode(setting.Header)}" +
                $"&dil=TR";

            try
            {
                var response = await _httpClient.GetAsync(url);
                var result = (await response.Content.ReadAsStringAsync()).Trim();

                // Netgsm başarı kodları: "00" (hemen iletildi) veya "01" + jobID (sıraya alındı)
                // Tüm 2-haneli rakamla başlayan yanıtlar HARİÇ 00 ve 01 → hata
                var isSuccess = response.IsSuccessStatusCode &&
                                (result.StartsWith("00") || result.StartsWith("01"));

                return new SmsResult
                {
                    IsSuccess = isSuccess,
                    Message = isSuccess ? "SMS gönderildi." : $"Netgsm hata kodu: {result}",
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
