using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using System.Text;
using System.Xml.Linq;

namespace FirmaRadar.Services.Sms.Providers
{
    /// <summary>
    /// Mutlucell XML API
    /// Başarı: HTTP 200 + XML yanıtında <status> = 0 (sıfır = başarılı).
    /// Hata: <status> 0'dan farklı veya "ERROR" içeriyor.
    /// </summary>
    public class MutlucellProvider : ISmsProvider
    {
        private readonly HttpClient _httpClient;

        public MutlucellProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<SmsResult> SendAsync(TenantSmsSetting setting, string phone, string message)
        {
            var xml = $@"<smspack ka=""{System.Security.SecurityElement.Escape(setting.Username)}"" pwd=""{System.Security.SecurityElement.Escape(setting.Password)}"" org=""{System.Security.SecurityElement.Escape(setting.Header)}"">
    <mesaj>
        <metin>{System.Security.SecurityElement.Escape(message)}</metin>
        <nums>{System.Security.SecurityElement.Escape(phone)}</nums>
    </mesaj>
</smspack>";

            try
            {
                var content = new StringContent(xml, Encoding.UTF8, "text/xml");
                var response = await _httpClient.PostAsync("https://smsgw.mutlucell.com/smsgw-ws/sndblkex", content);
                var result = await response.Content.ReadAsStringAsync();

                bool isSuccess = false;
                string statusValue = string.Empty;

                try
                {
                    var doc = XDocument.Parse(result);
                    statusValue = doc.Descendants("status").FirstOrDefault()?.Value?.Trim() ?? string.Empty;
                    // Mutlucell: status=0 başarı, diğerleri hata
                    isSuccess = response.IsSuccessStatusCode && statusValue == "0";
                }
                catch (System.Xml.XmlException)
                {
                    // Düz metin yanıt: başarılıysa "$paketId#kredi", değilse yalnızca hata kodu (20, 23, 30 ...)
                    statusValue = result.Trim();
                    isSuccess = response.IsSuccessStatusCode && statusValue.StartsWith('$');
                }

                return new SmsResult
                {
                    IsSuccess = isSuccess,
                    Message = isSuccess ? "SMS gönderildi." : $"Mutlucell hata: {statusValue}",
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
