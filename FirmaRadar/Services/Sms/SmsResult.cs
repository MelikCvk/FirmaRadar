namespace FirmaRadar.Services.Sms
{
    public class SmsResult
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;
    }
}