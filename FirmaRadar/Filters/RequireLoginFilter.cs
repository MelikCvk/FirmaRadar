using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FirmaRadar.Filters
{
    /// <summary>Her istekte girişi, hesabın açık olduğunu, süreyi ve yetkiyi denetler.</summary>
    public class RequireLoginFilter : IAsyncActionFilter
    {
        private static readonly HashSet<string> PublicActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Account/Login",
            "Account/Register",
            "Account/Logout",
            "Account/Setup",
            "Account/Forgot",
            "Account/Reset",
            "Google/Start",
            "Google/Callback",
            "Google/Link",
            "Google/Register",
            "Landing/Index",
            "Landing/Demo",
            "Landing/Contact",
            "Landing/Topic",
            "Landing/Lists",
            "Landing/List",
            "Home/Terms",
            "Home/Sales",
            "Billing/Result",
            "Billing/Callback",
            "Home/Error",
            "Home/Privacy",
            "Unsubscribe/Index"
        };

        // Bütün müşterileri etkileyen ekranlar
        private static readonly HashSet<string> SuperAdminControllers = new(StringComparer.OrdinalIgnoreCase)
        {
            "SuperAdmin",
            "SectorOptions"
        };

        private readonly AuthService _auth;
        private readonly LimitService _limits;
        private readonly SiteSettings _settings;

        public RequireLoginFilter(AuthService auth, LimitService limits, SiteSettings settings)
        {
            _auth = auth;
            _limits = limits;
            _settings = settings;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";

            if (PublicActions.Contains($"{controller}/{action}"))
            {
                await next();
                return;
            }

            var http = context.HttpContext;
            var user = await _auth.GetUserAsync(http);

            if (user == null)
            {
                _auth.SignOut(http);
                // Girişten sonra istenen sayfa açılsın
                var yol = http.Request.Path + http.Request.QueryString;
                context.Result = HttpMethods.IsGet(http.Request.Method) && yol != "/panel" && http.Request.Path != "/cikis"
                    ? new RedirectResult("/giris?donus=" + Uri.EscapeDataString(yol).Replace("%2F", "/"))
                    : new RedirectToActionResult("Login", "Account", null);
                return;
            }

            // Ekranlar bu bilgileri Session'dan okur; her istekte güncel değerlerle yazılır
            http.Session.SetInt32("UserId", user.Id);
            http.Session.SetString("FullName", user.FullName);
            http.Session.SetString("Role", user.Role);

            if (user.TenantId.HasValue) http.Session.SetInt32("TenantId", user.TenantId.Value);
            else http.Session.Remove("TenantId");

            if (user.Role != "SuperAdmin")
            {
                if (SuperAdminControllers.Contains(controller))
                {
                    context.Result = new RedirectToActionResult("Index", "Home", null);
                    return;
                }

                if (_settings.Maintenance && !controller.Equals("Account", StringComparison.OrdinalIgnoreCase))
                {
                    http.Response.StatusCode = 503;
                    http.Response.Headers.RetryAfter = "600";
                    context.Result = new ViewResult { ViewName = "Maintenance" };
                    return;
                }

                if (!controller.Equals("Account", StringComparison.OrdinalIgnoreCase) &&
                    !controller.Equals("Billing", StringComparison.OrdinalIgnoreCase) && await _limits.IsExpiredAsync(user.TenantId!.Value))
                {
                    context.Result = new RedirectToActionResult("Expired", "Account", null);
                    return;
                }
            }

            await next();
        }
    }
}
