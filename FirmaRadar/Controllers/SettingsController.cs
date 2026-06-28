using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class SettingsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}