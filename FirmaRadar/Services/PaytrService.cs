using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Services
{
    /// <summary>PayTR iFrame API ile paket satışı. Kart bilgisi bu siteye hiç gelmez.</summary>
    public class PaytrService(IHttpClientFactory http, SiteSettings settings, AppDbContext db, ILogger<PaytrService> logger)
    {
        private const string TokenUrl = "https://www.paytr.com/odeme/api/get-token";
        public const string FrameUrl = "https://www.paytr.com/odeme/guvenli/";

        public static string Sign(string key, string text) =>
            Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text)));

        public async Task<(PaymentOrder Order, string? Token, string? Error)> StartAsync(AppUser user, Tenant tenant, SubscriptionPlan plan, string ip, string siteUrl, IndirimKuponu? kupon = null)
        {
            var order = new PaymentOrder
            {
                OrderNo = "FR" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)),
                TenantId = tenant.Id, SubscriptionPlanId = plan.Id, PlanName = plan.PlanName, Amount = Math.Round(plan.MonthlyPrice, 2)
            };
            if (kupon != null)
            {
                order.Discount = kupon.IndirimTutari(order.Amount);
                order.Amount -= order.Discount;
                order.Coupon = kupon.Kod;
            }
            db.PaymentOrders.Add(order);
            await db.SaveChangesAsync();

            string no = settings["PaytrNo"], key = settings["PaytrKey"], salt = settings["PaytrSalt"], test = settings["PaytrTest"] == "1" ? "1" : "0";
            var amount = ((long)Math.Round(order.Amount * 100)).ToString(CultureInfo.InvariantCulture);
            var basket = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]
            {
                new object[] { $"{settings["MarkaAdi"]} {plan.PlanName} (1 ay)", order.Amount.ToString("0.00", CultureInfo.InvariantCulture), 1 }
            })));

            var form = new Dictionary<string, string>
            {
                ["merchant_id"] = no, ["user_ip"] = ip, ["merchant_oid"] = order.OrderNo, ["email"] = user.Email,
                ["payment_amount"] = amount, ["user_basket"] = basket, ["debug_on"] = "0", ["no_installment"] = "1", ["max_installment"] = "0",
                ["paytr_token"] = Sign(key, no + ip + order.OrderNo + user.Email + amount + basket + "1" + "0" + "TL" + test + salt),
                ["user_name"] = user.FullName, ["user_address"] = tenant.CompanyName, ["user_phone"] = "05000000000",
                ["merchant_ok_url"] = $"{siteUrl}/odeme/sonuc", ["merchant_fail_url"] = $"{siteUrl}/odeme/sonuc?hata=1",
                ["timeout_limit"] = "30", ["currency"] = "TL", ["test_mode"] = test, ["lang"] = "tr"
            };

            try
            {
                using var response = await http.CreateClient().PostAsync(TokenUrl, new FormUrlEncodedContent(form));
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (json.RootElement.GetProperty("status").GetString() == "success")
                    return (order, json.RootElement.GetProperty("token").GetString(), null);

                var reason = json.RootElement.TryGetProperty("reason", out var r) ? r.GetString() : "bilinmiyor";
                logger.LogError("PayTR ödeme sayfası açmadı: {Reason}", reason);
                order.Error = Helpers.Text.Cut(reason, 300);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                logger.LogError(ex, "PayTR'ye ulaşılamadı");
                order.Error = "PayTR'ye ulaşılamadı.";
            }

            order.Status = PaymentOrder.Failed;
            await db.SaveChangesAsync();
            return (order, null, "Ödeme sayfası şu an açılamıyor. Biraz sonra tekrar deneyin.");
        }

        public bool IsAuthentic(string orderNo, string status, string total, string? hash) =>
            settings.PaytrReady && !string.IsNullOrEmpty(hash) && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(Sign(settings["PaytrKey"], orderNo + settings["PaytrSalt"] + status + total)), Encoding.UTF8.GetBytes(hash));

        /// <summary>Paketi açar. PayTR aynı bildirimi birkaç kez gönderebilir; paket yalnızca bir kez uzar.</summary>
        public async Task CompleteAsync(string orderNo, long totalKurus)
        {
            var order = await db.PaymentOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderNo == orderNo);

            if (order == null)
            {
                logger.LogError("Bilinmeyen sipariş için ödeme bildirimi: {OrderNo}", orderNo);
                return;
            }

            if (totalKurus < (long)Math.Round(order.Amount * 100))
            {
                logger.LogError("Sipariş {OrderNo} eksik ödendi", orderNo);
                await db.PaymentOrders.Where(x => x.Id == order.Id && x.Status != PaymentOrder.Paid)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Error, "Ödenen tutar eksik; elle kontrol edin."));
                return;
            }

            await using var tx = await db.Database.BeginTransactionAsync();
            var now = DateTime.Now;

            if (await db.PaymentOrders.Where(x => x.Id == order.Id && x.Status != PaymentOrder.Paid).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, PaymentOrder.Paid).SetProperty(x => x.PaidAt, now).SetProperty(x => x.Error, (string?)null)) == 0)
                return;

            var tenant = await db.Tenants.FirstAsync(x => x.Id == order.TenantId);
            var active = await db.TenantSubscriptions.Where(x => x.TenantId == tenant.Id && x.IsActive).ToListAsync();

            // Aynı paket uzatılıyorsa kalan günler yanmaz
            var from = tenant.PackageName == order.PlanName && active.Max(x => x.EndsAt) is { } end && end > now ? end : now;

            active.ForEach(x => x.IsActive = false);
            tenant.PackageName = order.PlanName;
            db.TenantSubscriptions.Add(new TenantSubscription { TenantId = tenant.Id, SubscriptionPlanId = order.SubscriptionPlanId, StartedAt = now, EndsAt = from.AddMonths(1) });
            db.AuditLogs.Add(new AuditLog { TenantId = tenant.Id, Description = $"{order.PlanName} paketi ödendi: {order.Amount:0.00} TL ({order.OrderNo})" });

            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        public Task FailAsync(string orderNo, string? reason) =>
            db.PaymentOrders.Where(x => x.OrderNo == orderNo && x.Status == PaymentOrder.Pending).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, PaymentOrder.Failed)
                .SetProperty(x => x.Error, Helpers.Text.Cut(string.IsNullOrWhiteSpace(reason) ? "Ödeme tamamlanmadı." : reason, 300)));
    }
}
