using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FirmaRadar.Filters
{
    public class RequireLoginFilter : IActionFilter
    {
        private static readonly HashSet<string> _publicActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "Account/Login",
            "Account/Register",
            "Account/Logout",
            "Home/Error"
        };

        public void OnActionExecuting(ActionExecutingContext context)
        {
            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";
            var key = $"{controller}/{action}";

            if (_publicActions.Contains(key))
                return;

            var userId = context.HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                context.Result = new RedirectToActionResult("Login", "Account", null);
                return;
            }

            // SuperAdmin sayfasına sadece SuperAdmin girebilir
            if (controller.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                var role = context.HttpContext.Session.GetString("Role");
                if (role != "SuperAdmin")
                {
                    context.Result = new RedirectToActionResult("Index", "Home", null);
                }
            }
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
