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

        public RequireLoginFilter(AuthService auth, LimitService limits)
        {
            _auth = auth;
            _limits = limits;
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
                context.Result = new RedirectToActionResult("Login", "Account", null);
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

                if (!controller.Equals("Account", StringComparison.OrdinalIgnoreCase) && await _limits.IsExpiredAsync(user.TenantId!.Value))
                {
                    context.Result = new RedirectToActionResult("Expired", "Account", null);
                    return;
                }
            }

            await next();
        }
    }
}
