using Microsoft.EntityFrameworkCore;
using FirmaRadar.Data;
using FirmaRadar.Services;
using Microsoft.AspNetCore.Mvc;

namespace FirmaRadar.Controllers
{
    public class UnsubscribeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UnsubscribeLinks _links;

        public UnsubscribeController(AppDbContext context, UnsubscribeLinks links)
        {
            _context = context;
            _links = links;
        }

        // Mail programları bağlantıları kendiliğinden açabildiği için çıkış, düğmeyle onaylanır
        [HttpGet]
        public IActionResult Index(string? t)
        {
            ViewBag.Token = t;
            ViewBag.Valid = _links.Read(t) != null;
            return View();
        }

        // Mail programları tek tıkla çıkışı doğrudan gönderir; yetki, bağlantıdaki şifreli koddadır
        [HttpPost, IgnoreAntiforgeryToken]
        [ActionName("Index")]
        public IActionResult Confirm(string? t)
        {
            var id = _links.Read(t);
            var lead = id == null ? null : _context.Leads.IgnoreQueryFilters().FirstOrDefault(x => x.Id == id);

            // Çöp kutusundaki firma geri alınırsa da ileti almasın; tamamen silinmişse sonuç aynıdır: artık ileti almaz
            if (lead != null && lead.UnsubscribedAt == null)
            {
                lead.UnsubscribedAt = DateTime.Now;
                _context.SaveChanges();
            }

            ViewBag.Valid = id != null;
            ViewBag.Done = id != null;
            return View("Index");
        }
    }
}
