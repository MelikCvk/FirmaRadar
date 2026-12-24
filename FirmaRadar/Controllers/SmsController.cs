using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using FirmaRadar.Services.Sms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class SmsController : Controller
    {
        /// <summary>Tek istekte gönderilecek en fazla SMS; kalanlar için düğmeye yeniden basılır.</summary>
        public const int BulkSize = 100;

        private readonly AppDbContext _context;
        private readonly SmsProviderFactory _smsProviderFactory;
        private readonly LimitService _limits;

        public SmsController(AppDbContext context, SmsProviderFactory smsProviderFactory, LimitService limits)
        {
            _context = context;
            _smsProviderFactory = smsProviderFactory;
            _limits = limits;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<Lead> GetAuthorizedLeads()
        {
            var leads = _context.Leads.AsQueryable();

            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                leads = leads.Where(x => x.TenantId == tenantId);
            }

            return leads;
        }

        public IActionResult Index()
        {
            // Sabit hatlar SMS alamaz; yalnızca cep numaraları listelenir
            var leads = GetAuthorizedLeads().AsNoTracking()
                .Where(x => !string.IsNullOrEmpty(x.Phone) && x.UnsubscribedAt == null)
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            var mobile = leads.Where(x => Phone.ToMobile(x.Phone) != null).ToList();

            ViewBag.Leads = mobile;
            ViewBag.LandlineCount = leads.Count - mobile.Count;
            ViewBag.Statuses = LeadStatuses.All;

            var logs = _context.SmsLogs.AsNoTracking()
                .Where(x => GetAuthorizedLeads().Any(l => l.Id == x.LeadId))
                .OrderByDescending(x => x.SentAt)
                .Take(200)
                .ToList();

            return View(logs);
        }

        private IActionResult Fail(string message)
        {
            TempData["Error"] = message;
            return RedirectToAction("Index");
        }

        private Task<TenantSmsSetting?> GetSettingAsync()
        {
            var tenantId = CurrentTenantId();
            return _context.TenantSmsSettings.FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IsActive);
        }

        private static string? ValidateMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return "SMS mesajı boş olamaz.";

            return message.Trim().Length > 160 ? "SMS en fazla 160 karakter olabilir." : null;
        }

        [HttpPost]
        public async Task<IActionResult> Send(int leadId, string message)
        {
            if (ValidateMessage(message) is { } invalid)
                return Fail(invalid);

            var lead = await GetAuthorizedLeads().FirstOrDefaultAsync(x => x.Id == leadId);
            var phone = Phone.ToMobile(lead?.Phone);

            if (lead == null || phone == null)
                return Fail("Firma bulunamadı veya cep telefonu numarası yok.");

            if (lead.UnsubscribedAt != null)
                return Fail("Bu firma ileti almak istemiyor (listeden çıktı).");

            var setting = await GetSettingAsync();

            if (setting == null)
                return Fail("SMS ayarları bulunamadı. Ayarlar bölümünden SMS sağlayıcı bilgilerini girin.");

            if (!await _limits.TryConsumeAsync(CurrentTenantId(), UsageKind.Sms))
                return Fail("Bu ayki SMS hakkınız doldu.");

            var result = await SendAndLogAsync(setting, lead, phone, message.Trim());

            if (result.IsSuccess) TempData["Success"] = "SMS başarıyla gönderildi.";
            else TempData["Error"] = "SMS gönderilemedi: " + Text.Cut(result.Message, 300);

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> SendBulk(string targetGroup, string? targetStatus, string message)
        {
            if (ValidateMessage(message) is { } invalid)
                return Fail(invalid);

            message = message.Trim();

            var setting = await GetSettingAsync();

            if (setting == null)
                return Fail("SMS ayarları bulunamadı. Ayarlar bölümünden SMS sağlayıcı bilgilerini girin.");

            // Aynı mesajı almış firmaya bir daha gönderilmez; böylece kalanlar için yeniden basmak güvenlidir
            var query = GetAuthorizedLeads()
                .Where(x => !string.IsNullOrEmpty(x.Phone) && x.UnsubscribedAt == null)
                .Where(x => !_context.SmsLogs.Any(l => l.LeadId == x.Id && l.IsSuccess && l.Message == message));

            switch (targetGroup)
            {
                case "all": break;
                case "new": query = query.Where(x => x.Status == "Yeni"); break;
                case "customers": query = query.Where(x => x.Status == "Müşteri Oldu"); break;
                case "status" when !string.IsNullOrWhiteSpace(targetStatus): query = query.Where(x => x.Status == targetStatus); break;
                default: return Fail("Hedef grup seçin.");
            }

            // Aynı numarayı kullanan şubelere tek SMS gider
            var targets = (await query.OrderByDescending(x => x.CreatedAt).ToListAsync())
                .Select(x => (Lead: x, Phone: Phone.ToMobile(x.Phone)))
                .Where(x => x.Phone != null)
                .DistinctBy(x => x.Phone)
                .ToList();

            if (targets.Count == 0)
                return Fail("Bu mesajı almamış, cep telefonu olan firma bulunamadı.");

            int success = 0, failed = 0;
            string? stop = null;

            foreach (var (lead, phone) in targets.Take(BulkSize))
            {
                if (!await _limits.TryConsumeAsync(CurrentTenantId(), UsageKind.Sms))
                {
                    stop = "Bu ayki SMS hakkınız doldu.";
                    break;
                }

                var result = await SendAndLogAsync(setting, lead, phone!, message);

                if (result.IsSuccess) success++;
                else failed++;

                // Baştan hep hata geliyorsa ayar yanlıştır; bütün listeyi boşuna deneme
                if (success == 0 && failed == 3)
                {
                    stop = "İlk 3 SMS gönderilemedi, işlem durduruldu: " + Text.Cut(result.Message, 200);
                    break;
                }
            }

            var left = targets.Count - success - failed;

            if (success > 0)
                TempData["Success"] = $"{success} SMS gönderildi." + (stop == null && left > 0 ? $" Kalan {left} firma için aynı mesajla tekrar gönderin." : "");

            if (stop != null) TempData["Error"] = stop;
            else if (failed > 0) TempData["Error"] = $"{failed} SMS gönderilemedi; ayrıntı SMS geçmişinde.";

            return RedirectToAction("Index");
        }

        private async Task<SmsResult> SendAndLogAsync(TenantSmsSetting setting, Lead lead, string phone, string message)
        {
            var result = await _smsProviderFactory.Create(setting.ProviderName).SendAsync(setting, phone, message);

            _context.SmsLogs.Add(new SmsLog
            {
                LeadId = lead.Id,
                ToPhone = phone,
                Message = message,
                IsSuccess = result.IsSuccess,
                ErrorMessage = result.IsSuccess ? null : Text.Cut(result.Message, 500)
            });

            if (result.IsSuccess) LeadStatuses.MarkContacted(lead, "SMS Gönderildi");
            else await _limits.RefundAsync(CurrentTenantId(), UsageKind.Sms);

            await _context.SaveChangesAsync();
            return result;
        }
    }
}
