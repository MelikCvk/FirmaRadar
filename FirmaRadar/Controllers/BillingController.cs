using System.Globalization;
using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class BillingController(AppDbContext db, PaytrService paytr, SiteSettings settings, LimitService limits, UnsubscribeLinks links, AttemptLimiter limiter) : Controller
    {
        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        private static bool HasEnd(IEnumerable<TenantSubscription> active) => active.Any() && active.All(x => x.EndsAt != null);

        public async Task<IActionResult> Index()
        {
            if (TenantId is not { } id)
                return RedirectToAction("Index", "SuperAdmin");

            var active = await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == id && x.IsActive).ToListAsync();

            ViewBag.Plan = limits.GetPlan(id);
            ViewBag.EndsAt = HasEnd(active) ? active.Max(x => x.EndsAt) : null;
            ViewBag.CanBuy = settings.PaytrReady && HasEnd(active);
            ViewBag.SupportEmail = settings.SupportEmail;
            ViewBag.Orders = await db.PaymentOrders.AsNoTracking().Where(x => x.TenantId == id && x.Status != PaymentOrder.Pending)
                .OrderByDescending(x => x.Id).Take(20).ToListAsync();

            return View(await db.SubscriptionPlans.AsNoTracking().Where(x => x.PlanName != SubscriptionPlan.Trial).OrderBy(x => x.MonthlyPrice).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Start(int planId, bool terms)
        {
            IActionResult Fail(string message)
            {
                TempData["Error"] = message;
                return RedirectToAction("Index");
            }

            if (TenantId is not { } id || !settings.PaytrReady)
                return Fail("Online ödeme şu an kapalı.");

            if (!terms)
                return Fail("Devam etmek için satış sözleşmesini onaylayın.");

            var plan = await db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == planId && x.MonthlyPrice > 0);

            // Süresiz hesap ödeme yaparsa süreli hale gelirdi
            if (plan == null || !HasEnd(await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == id && x.IsActive).ToListAsync()))
                return Fail("Bu paket satın alınamıyor.");

            var key = $"odeme:{id}";
            if (limiter.IsBlocked(key, 20))
                return Fail("Çok fazla ödeme denemesi yapıldı. Bir saat sonra tekrar deneyin.");
            limiter.Hit(key, TimeSpan.FromHours(1));

            var userId = HttpContext.Session.GetInt32("UserId");
            var user = await db.AppUsers.AsNoTracking().Include(x => x.Tenant).FirstAsync(x => x.Id == userId);
            var ip = HttpContext.Connection.RemoteIpAddress is { } a ? (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToString() : "127.0.0.1";

            var (order, token, error) = await paytr.StartAsync(user, user.Tenant!, plan, ip, links.SiteUrl(Request));
            if (token == null)
                return Fail(error!);

            ViewBag.Token = token;
            return View("Pay", order);
        }

        /// <summary>PayTR müşteriyi buraya döndürür. Yalnızca bilgi verir; paketi imzalı bildirim (Callback) açar.</summary>
        [IgnoreAntiforgeryToken]
        public IActionResult Result(int? hata)
        {
            ViewBag.Failed = hata == 1;
            return View();
        }

        /// <summary>PayTR'nin sunucudan sunucuya bildirimi. İmza doğrulanmadan hiçbir şey yapılmaz.</summary>
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Callback()
        {
            if (!Request.HasFormContentType)
                return BadRequest();

            var f = await Request.ReadFormAsync();
            string orderNo = f["merchant_oid"].ToString(), status = f["status"].ToString(), total = f["total_amount"].ToString();

            if (!paytr.IsAuthentic(orderNo, status, total, f["hash"].ToString()))
            {
                HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>()!.Enabled = false;
                return StatusCode(400, "hash");
            }

            if (status == "success" && long.TryParse(total, NumberStyles.None, CultureInfo.InvariantCulture, out var kurus))
                await paytr.CompleteAsync(orderNo, kurus);
            else
                await paytr.FailAsync(orderNo, f["failed_reason_msg"].ToString());

            return Content("OK");
        }
    }
}
