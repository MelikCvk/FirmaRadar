using FirmaRadar.Models;
using FirmaRadar.Services.Sms;
using System.Text;
using System.Xml.Linq;

namespace FirmaRadar.Services.Sms.Providers
{
    /// <summary>
    /// İleti Merkezi XML API
    /// Başarı: XML yanıtında <code>200</code> değeri.
    /// Hata: XML parse edilir, <code> değeri 200 değilse hata.
    /// </summary>
    public class IletiMerkeziProvider : ISmsProvider
    {
        private readonly HttpClient _httpClient;

        public IletiMerkeziProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<SmsResult> SendAsync(TenantSmsSetting setting, string phone, string message)
        {
            var xml = $@"
<request>
    <authentication>
        <username>{System.Security.SecurityElement.Escape(setting.Username)}</username>
        <password>{System.Security.SecurityElement.Escape(setting.Password)}</password>
    </authentication>
    <order>
        <sender>{System.Security.SecurityElement.Escape(setting.Header)}</sender>
        <sendDateTime></sendDateTime>
        <message>
            <text>{System.Security.SecurityElement.Escape(message)}</text>
            <receipents>
                <number>{System.Security.SecurityElement.Escape(phone)}</number>
            </receipents>
        </message>
    </order>
</request>";

            try
            {
                var content = new StringContent(xml, Encoding.UTF8, "application/xml");
                var response = await _httpClient.PostAsync("https://api.iletimerkezi.com/v1/send-sms", content);
                var result = await response.Content.ReadAsStringAsync();

                // XML'i parse et, <code> elementini oku
                bool isSuccess = false;
                string codeValue = string.Empty;

                try
                {
                    var doc = XDocument.Parse(result);
                    codeValue = doc.Descendants("code").FirstOrDefault()?.Value?.Trim() ?? string.Empty;
                    isSuccess = codeValue == "200";
                }
                catch
                {
                    // XML parse başarısızsa kesinlikle hata
                    isSuccess = false;
                }

                return new SmsResult
                {
                    IsSuccess = isSuccess,
                    Message = isSuccess ? "SMS gönderildi." : $"İletiMerkezi hata kodu: {codeValue}",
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
