using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class SmsTemplatesController(AppDbContext db) : Controller
    {
        private int? TenantId => HttpContext.Session.GetInt32("TenantId");

        public async Task<IActionResult> Index()
        {
            var id = TenantId;
            return View(await db.SmsTemplates.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x => x.TemplateName).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Create(string templateName, string message)
        {
            templateName = (templateName ?? "").Trim();
            message = (message ?? "").Trim();

            if (templateName.Length is 0 or > 150 || message.Length is 0 or > 160)
                TempData["Error"] = "Şablon adı ve en fazla 160 karakterlik bir mesaj yazın.";
            else
            {
                db.SmsTemplates.Add(new SmsTemplate { TenantId = TenantId, TemplateName = templateName, Message = message });
                await db.SaveChangesAsync();
                TempData["Success"] = "Şablon eklendi.";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var tenantId = TenantId;
            await db.SmsTemplates.Where(x => x.Id == id && x.TenantId == tenantId).ExecuteDeleteAsync();
            return RedirectToAction("Index");
        }
    }
}
