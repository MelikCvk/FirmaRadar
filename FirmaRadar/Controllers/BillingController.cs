using System.Globalization;
using FirmaRadar.Data;
using FirmaRadar.Models;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class BillingController(AppDbContext db, PaytrService paytr, SiteSettings settings, LimitService limits, UnsubscribeLinks links, AttemptLimiter limiter, KuponServisi kuponlar) : Controller
    {
        /// <summary>Formdan gelen indirim kodunu doğrular; kod yoksa (null, null).</summary>
        private async Task<(IndirimKuponu? Kupon, string? Hata)> KuponAsync(string? kod, int tenantId, SubscriptionPlan plan, int? haricSiparis = null)
        {
            if (string.IsNullOrWhiteSpace(kod)) return (null, null);
            var (k, hata) = await kuponlar.BulAsync(kod, tenantId, haricSiparis);
            return hata != null ? (null, hata) : KuponServisi.UygunlukHatasi(k!, plan) is { } uh ? (null, uh) : (k, null);
        }

        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        private static bool HasEnd(IEnumerable<TenantSubscription> active) => active.Any() && active.All(x => x.EndsAt != null);

        public async Task<IActionResult> Index(string? kupon)
        {
            if (TenantId is not { } id)
                return RedirectToAction("Index", "SuperAdmin");

            if (!string.IsNullOrWhiteSpace(kupon) && kupon.Length <= 30)
            {
                ViewBag.KuponKodu = KuponServisi.Temizle(kupon);
                (ViewBag.Kupon, ViewBag.KuponHata) = await kuponlar.BulAsync(kupon, id);
            }

            var active = await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == id && x.IsActive).ToListAsync();

            var current = limits.GetPlan(id);
            var planId = current?.Id;
            ViewBag.Plan = current;
            ViewBag.EndsAt = HasEnd(active) ? active.Max(x => x.EndsAt) : null;
            ViewBag.CanBuy = settings.PaytrReady && HasEnd(active);
            ViewBag.CanTransfer = settings.HavaleHazir && HasEnd(active);
            ViewBag.SupportEmail = settings.SupportEmail;
            ViewBag.Orders = await db.PaymentOrders.AsNoTracking().Where(x => x.TenantId == id && x.Status != PaymentOrder.Pending)
                .OrderByDescending(x => x.Id).Take(20).ToListAsync();

            return View(await db.SubscriptionPlans.AsNoTracking().Where(x => x.PlanName != SubscriptionPlan.Trial).Where(x => x.IsVisible || x.Id == planId).OrderBy(x => x.SortOrder).ThenBy(x => x.MonthlyPrice).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Start(int planId, bool terms, string? kupon)
        {
            IActionResult Fail(string message)
            {
                TempData["Error"] = message;
                return string.IsNullOrWhiteSpace(kupon) ? RedirectToAction("Index") : RedirectToAction("Index", new { kupon });
            }

            if (TenantId is not { } id || !settings.PaytrReady)
                return Fail("Online ödeme şu an kapalı.");

            if (!terms)
                return Fail("Devam etmek için satış sözleşmesini onaylayın.");

            var plan = await SellablePlanAsync(planId);

            // Süresiz hesap ödeme yaparsa süreli hale gelirdi
            if (plan == null || !HasEnd(await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == id && x.IsActive).ToListAsync()))
                return Fail("Bu paket satın alınamıyor.");

            var (indirim, kuponHata) = await KuponAsync(kupon, id, plan);
            if (kuponHata != null)
                return Fail(kuponHata);

            var key = $"odeme:{id}";
            if (limiter.IsBlocked(key, 20))
                return Fail("Çok fazla ödeme denemesi yapıldı. Bir saat sonra tekrar deneyin.");
            limiter.Hit(key, TimeSpan.FromHours(1));

            var userId = HttpContext.Session.GetInt32("UserId");
            var user = await db.AppUsers.AsNoTracking().Include(x => x.Tenant).FirstAsync(x => x.Id == userId);
            var ip = HttpContext.Connection.RemoteIpAddress is { } a ? (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToString() : "127.0.0.1";

            var (order, token, error) = await paytr.StartAsync(user, user.Tenant!, plan, ip, links.SiteUrl(Request), indirim);
            if (token == null)
                return Fail(error!);

            ViewBag.Token = token;
            return View("Pay", order);
        }

        private Task<SubscriptionPlan?> SellablePlanAsync(int planId) =>
            db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == planId && x.MonthlyPrice > 0 && x.PlanName != SubscriptionPlan.Trial);

        /// <summary>Havale ile sipariş açar. Paket, yönetici ödemeyi onaylayınca başlar.</summary>
        [HttpPost]
        public async Task<IActionResult> Transfer(int planId, bool terms, string? kupon)
        {
            IActionResult Fail(string message)
            {
                TempData["Error"] = message;
                return string.IsNullOrWhiteSpace(kupon) ? RedirectToAction("Index") : RedirectToAction("Index", new { kupon });
            }

            if (TenantId is not { } id || !settings.HavaleHazir)
                return Fail("Havale ile satış şu an kapalı.");

            if (!terms)
                return Fail("Devam etmek için satış sözleşmesini onaylayın.");

            var plan = await SellablePlanAsync(planId);

            if (plan == null || !HasEnd(await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == id && x.IsActive).ToListAsync()))
                return Fail("Bu paket satın alınamıyor.");

            // Bekleyen sipariş varsa yenisi açılmaz, seçilen pakete göre güncellenir
            var order = await db.PaymentOrders.FirstOrDefaultAsync(x => x.TenantId == id && x.Method == PaymentOrder.Transfer && x.Status == PaymentOrder.Pending);

            // Bekleyen sipariş kodu zaten kullanıyorsa kendi hakkını yemesin (çift tıklama, paket değiştirme)
            var (indirim, kuponHata) = await KuponAsync(kupon, id, plan, order?.Id);
            if (kuponHata != null)
                return Fail(kuponHata);
            if (order == null)
            {
                string no;
                do no = "FR" + System.Security.Cryptography.RandomNumberGenerator.GetInt32(100_000, 1_000_000);
                while (await db.PaymentOrders.AnyAsync(x => x.OrderNo == no));
                db.PaymentOrders.Add(order = new PaymentOrder { TenantId = id, OrderNo = no, Method = PaymentOrder.Transfer });
            }

            order.SubscriptionPlanId = plan.Id;
            order.PlanName = plan.PlanName;
            order.Amount = Math.Round(plan.MonthlyPrice, 2);
            order.Discount = indirim?.IndirimTutari(order.Amount) ?? 0;
            order.Amount -= order.Discount;
            order.Coupon = indirim?.Kod;
            order.CreatedAt = DateTime.Now;
            await db.SaveChangesAsync();
            return RedirectToAction("TransferOrder", new { id = order.OrderNo });
        }

        [HttpGet]
        public async Task<IActionResult> TransferOrder(string id)
        {
            var tenantId = TenantId;
            var order = await db.PaymentOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderNo == id && x.TenantId == tenantId && x.Method == PaymentOrder.Transfer);
            return order == null ? RedirectToAction("Index") : View(order);
        }

        /// <summary>Müşteri "ödemeyi yaptım" der; yönetim ekranında onaya düşer.</summary>
        [HttpPost]
        public async Task<IActionResult> TransferDone(string id, [FromServices] SystemMailer mailer)
        {
            var tenantId = TenantId;
            var order = await db.PaymentOrders.Include(x => x.Tenant).FirstOrDefaultAsync(x => x.OrderNo == id && x.TenantId == tenantId && x.Method == PaymentOrder.Transfer && x.Status == PaymentOrder.Pending);

            if (order != null)
            {
                order.Status = PaymentOrder.Reported;
                await db.SaveChangesAsync();
                if (settings.SupportEmail != "")
                    mailer.Queue(settings.SupportEmail, "Havale bildirimi: " + order.OrderNo,
                        $"{order.Tenant!.CompanyName}\n{order.PlanName} · {order.Amount:0.00} TL{(order.Coupon != null ? $" ({order.Coupon} kodu ile {order.Discount:0.00} TL indirim)" : "")}\nAçıklama kodu: {order.OrderNo}\n\nHesabınızı kontrol edip Yönetim ekranından onaylayın.");
            }

            return RedirectToAction("TransferOrder", new { id });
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
