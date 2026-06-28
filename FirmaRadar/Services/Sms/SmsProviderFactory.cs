using FirmaRadar.Services.Sms.Providers;

namespace FirmaRadar.Services.Sms
{
    public class SmsProviderFactory
    {
        private readonly HttpClient _httpClient;

        public SmsProviderFactory(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public ISmsProvider Create(string providerName)
        {
            return providerName switch
            {
                "Netgsm" => new NetgsmProvider(_httpClient),
                "IletiMerkezi" => new IletiMerkeziProvider(_httpClient),
                "Verimor" => new VerimorProvider(_httpClient),
                "Mutlucell" => new MutlucellProvider(_httpClient),
                _ => new NetgsmProvider(_httpClient)
            };
        }
    }
}