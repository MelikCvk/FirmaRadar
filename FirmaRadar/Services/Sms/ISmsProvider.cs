using FirmaRadar.Models;

namespace FirmaRadar.Services.Sms
{
    public interface ISmsProvider
    {
        Task<SmsResult> SendAsync(TenantSmsSetting setting, string phone, string message);
    }
}