using FirmaRadar.Data;
using FirmaRadar.Helpers;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    /// <summary>Toplu mail ve SMS gönderimi. Buradaki işlem sıraya alır, gönderimi BulkWorker yapar.</summary>
    public class BulkController(AppDbContext db, BulkWorker worker, MessageSender sender, UnsubscribeLinks links, AuditService audit, LimitService limits) : Controller
    {
        private bool IsSuperAdmin => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<BulkJob> Jobs() => IsSuperAdmin ? db.BulkJobs : db.BulkJobs.Where(x => x.TenantId == TenantId);

        public sealed record Row(int Id, string Type, string Status, string? Subject, string Message, string? Error, DateTime CreatedAt, int Total, int Sent, int Failed, int Skipped);

        public async Task<IActionResult> Index() => View(await Jobs().AsNoTracking().OrderByDescending(x => x.Id).Take(50)
            .Select(x => new Row(x.Id, x.Type, x.Status, x.Subject, x.Message, x.Error, x.CreatedAt, x.Items.Count,
                x.Items.Count(i => i.Status == BulkJobItem.Sent), x.Items.Count(i => i.Status == BulkJobItem.Failed), x.Items.Count(i => i.Status == BulkJobItem.Skipped)))
            .ToListAsync());

        public async Task<IActionResult> Details(int id)
        {
            var job = await Jobs().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (job == null)
                return RedirectToAction("Index");

            ViewBag.Items = await db.BulkJobItems.IgnoreQueryFilters().AsNoTracking().Include(x => x.Lead).Where(x => x.BulkJobId == id)
                .OrderBy(x => x.Status == BulkJobItem.Failed ? 0 : 1).ThenBy(x => x.Id).Take(500).ToListAsync();
            return View(job);
        }

        [HttpPost]
        public async Task<IActionResult> Cancel(int id)
        {
            await Jobs().Where(x => x.Id == id && x.Status == BulkJob.Running).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, BulkJob.Stopped).SetProperty(x => x.Error, "Siz durdurdunuz.").SetProperty(x => x.CompletedAt, DateTime.Now));
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> Create(string type, string targetGroup, string? targetStatus, int? templateId, string? subject, string message, bool consent)
        {
            var isMail = type == BulkJob.Mail;

            IActionResult Fail(string text)
            {
                TempData["Error"] = text;
                return RedirectToAction("Index", isMail ? "Mail" : "Sms");
            }

            if (limits.IsLocked(TenantId, isMail ? UsageKind.Mail : UsageKind.Sms))
                return Fail($"{(isMail ? "Mail" : "SMS")} kampanyaları ücretli paketlerde açılır.");

            message = (message ?? "").Trim();
            subject = subject?.Trim();

            if (message == "" || (isMail && string.IsNullOrEmpty(subject)))
                return Fail(isMail ? "Konu ve mesaj zorunludur." : "SMS mesajı boş olamaz.");

            if (subject?.Length > 300 || message.Length > (isMail ? 20_000 : 160))
                return Fail(isMail ? "Konu veya mesaj çok uzun." : "SMS en fazla 160 karakter olabilir.");

            if (!consent)
                return Fail("Göndermek için ileti izni kutusunu işaretleyin.");

            if (isMail ? await sender.MailSettingAsync(TenantId) == null : await sender.SmsSettingAsync(TenantId) == null)
                return Fail(isMail ? MessageSender.NoMailSetting : MessageSender.NoSmsSetting);

            if (await db.BulkJobs.CountAsync(x => x.TenantId == TenantId && x.Status == BulkJob.Running) >= 5)
                return Fail("Süren 5 toplu gönderiminiz var. Önce onların bitmesini bekleyin.");

            // Yönetici yalnızca kendi eklediği firmalara gönderir; müşterilerin listelerine asla
            var tenantId = TenantId;
            var leads = db.Leads.AsNoTracking().Where(x => x.UnsubscribedAt == null && x.TenantId == tenantId);

            switch (targetGroup)
            {
                case "all": break;
                case "new": leads = leads.Where(x => x.Status == "Yeni"); break;
                case "customers": leads = leads.Where(x => x.Status == "Müşteri Oldu"); break;
                case "status" when !string.IsNullOrWhiteSpace(targetStatus): leads = leads.Where(x => x.Status == targetStatus); break;
                default: return Fail("Hedef grup seçin.");
            }

            // Aynı iletiyi almış ya da sırada bekleyen firmaya bir daha gönderilmez
            leads = leads.Where(x => !db.BulkJobItems.Any(i => i.LeadId == x.Id && i.BulkJob!.Type == type && i.BulkJob.Message == message && i.BulkJob.Subject == subject &&
                (i.Status == BulkJobItem.Sent || (i.Status == BulkJobItem.Queued && i.BulkJob.Status == BulkJob.Running))));

            // Aynı adresi ya da numarayı kullanan şubelere tek ileti gider
            var targets = (await leads.OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.Email, x.Phone }).ToListAsync())
                .Select(x => (x.Id, Address: isMail ? (string.IsNullOrWhiteSpace(x.Email) ? null : x.Email.Trim().ToLowerInvariant()) : Phone.ToMobile(x.Phone)))
                .Where(x => x.Address != null).DistinctBy(x => x.Address).ToList();

            if (targets.Count == 0 && isMail && targetGroup != "all")
                return Fail("Seçtiğiniz grupta bu maili almamış, e-postası olan firma yok. Mail attığınız firmanın durumu \"Mail Atıldı\" olur ve \"Yeni\" grubundan çıkar; hedef olarak \"E-postası olan tüm firmalar\"ı seçin.");

            if (targets.Count == 0)
                return Fail(isMail ? "Bu maili almamış, e-posta adresi olan firma bulunamadı." : "Bu mesajı almamış, cep telefonu olan firma bulunamadı.");

            db.BulkJobs.Add(new BulkJob
            {
                TenantId = TenantId, Type = isMail ? BulkJob.Mail : BulkJob.Sms, MailTemplateId = isMail ? templateId : null, Subject = isMail ? subject : null,
                Message = message, SiteUrl = links.SiteUrl(Request), Items = targets.Select(x => new BulkJobItem { LeadId = x.Id }).ToList()
            });
            await audit.WriteAsync($"{targets.Count} firmaya toplu {type} başlatıldı.");
            worker.Wake();

            TempData["Success"] = $"{targets.Count} firmaya gönderim başladı. Sayfadan ayrılabilirsiniz.";
            return RedirectToAction("Index");
        }
    }
}
