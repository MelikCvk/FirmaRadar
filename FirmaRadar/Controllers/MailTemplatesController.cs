using FirmaRadar.Data;
using FirmaRadar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FirmaRadar.Controllers
{
    public class MailTemplatesController : Controller
    {
        private readonly AppDbContext _context;

        public MailTemplatesController(AppDbContext context)
        {
            _context = context;
        }

        private bool IsSuperAdmin() => HttpContext.Session.GetString("Role") == "SuperAdmin";
        private int? CurrentTenantId() => HttpContext.Session.GetInt32("TenantId");

        private IQueryable<MailTemplate> GetAuthorizedTemplates()
        {
            var tenantId = CurrentTenantId();
            var templates = _context.MailTemplates.AsNoTracking().AsQueryable();

            if (!IsSuperAdmin())
            {
                templates = templates.Where(x =>
                    x.IsSystemTemplate ||
                    x.TenantId == tenantId);
            }

            return templates;
        }

        public IActionResult Index()
        {
            var tenantId = CurrentTenantId();

            var templates = GetAuthorizedTemplates()
                .OrderByDescending(x => x.IsSystemTemplate)
                .ThenByDescending(x => x.CreatedAt)
                .ToList();

            var hiddenTemplateIds = new List<int>();

            if (!IsSuperAdmin() && tenantId.HasValue)
            {
                hiddenTemplateIds = _context.TenantMailTemplatePreferences
                    .AsNoTracking()
                    .Where(x => x.TenantId == tenantId.Value && x.IsHidden)
                    .Select(x => x.MailTemplateId)
                    .ToList();
            }

            ViewBag.HiddenTemplateIds = hiddenTemplateIds;
            return View(templates);
        }

        [HttpGet]
        public IActionResult Create() => View(new MailTemplate());

        [HttpPost]
        public IActionResult Create(MailTemplate template)
        {
            if (!ModelState.IsValid) return View(template);

            template.CreatedAt = DateTime.Now;
            template.UpdatedAt = null;
            template.UsageCount = 0;
            template.IsActive = true;

            if (IsSuperAdmin())
                template.TenantId = null;
            else
            {
                template.TenantId = CurrentTenantId();
                template.IsSystemTemplate = false;
            }

            _context.MailTemplates.Add(template);
            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu kaydedildi.";
            return RedirectToAction("Index");
        }

        /// <summary>Mail ekranında yazılan metni şablon olarak saklar.</summary>
        [HttpPost]
        public IActionResult CreateFromMail(MailTemplate template)
        {
            template.IsSystemTemplate = IsSuperAdmin();
            if (ModelState.IsValid) Create(template);
            else TempData["Error"] = "Şablon adı, konu ve mesaj zorunludur.";
            return RedirectToAction("Index", "Mail");
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var template = GetAuthorizedTemplates().FirstOrDefault(x => x.Id == id);
            if (template == null) return NotFound();

            if (template.IsSystemTemplate && !IsSuperAdmin())
            {
                TempData["Error"] = "Sistem şablonları sadece SuperAdmin tarafından düzenlenebilir.";
                return RedirectToAction("Index");
            }

            return View(template);
        }

        [HttpPost]
        public IActionResult Edit(MailTemplate template)
        {
            var existing = _context.MailTemplates
                .FirstOrDefault(x => x.Id == template.Id);

            if (existing == null) return NotFound();

            // Yetki kontrolü
            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                if (existing.IsSystemTemplate || (existing.TenantId != tenantId))
                {
                    TempData["Error"] = "Bu şablonu düzenleme yetkiniz yok.";
                    return RedirectToAction("Index");
                }
            }

            existing.TemplateName = template.TemplateName;
            existing.Subject = template.Subject;
            existing.Body = template.Body;
            existing.IsActive = template.IsActive;
            existing.UpdatedAt = DateTime.Now;

            if (IsSuperAdmin())
                existing.IsSystemTemplate = template.IsSystemTemplate;

            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu güncellendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var template = _context.MailTemplates.FirstOrDefault(x => x.Id == id);
            if (template == null) return NotFound();

            if (template.IsSystemTemplate)
            {
                TempData["Error"] = "Sistem şablonları silinemez.";
                return RedirectToAction("Index");
            }

            // Yetki: sadece kendi tenant şablonunu silebilir
            if (!IsSuperAdmin())
            {
                var tenantId = CurrentTenantId();
                if (template.TenantId != tenantId)
                {
                    TempData["Error"] = "Bu şablonu silme yetkiniz yok.";
                    return RedirectToAction("Index");
                }
            }

            _context.MailTemplates.Remove(template);
            _context.SaveChanges();

            TempData["Success"] = "Mail şablonu silindi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult HideSystemTemplate(int id)
        {
            var tenantId = CurrentTenantId();
            if (tenantId == null)
            {
                TempData["Error"] = "Bu işlem sadece firma hesabı için kullanılabilir.";
                return RedirectToAction("Index");
            }

            var template = _context.MailTemplates.FirstOrDefault(x => x.Id == id && x.IsSystemTemplate);
            if (template == null) return NotFound();

            var preference = _context.TenantMailTemplatePreferences
                .FirstOrDefault(x => x.TenantId == tenantId.Value && x.MailTemplateId == id);

            if (preference == null)
            {
                _context.TenantMailTemplatePreferences.Add(new TenantMailTemplatePreference
                {
                    TenantId = tenantId.Value,
                    MailTemplateId = id,
                    IsHidden = true,
                    CreatedAt = DateTime.Now
                });
            }
            else
            {
                preference.IsHidden = true;
            }

            _context.SaveChanges();
            TempData["Success"] = "Sistem şablonu bu firma için gizlendi.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult ShowSystemTemplate(int id)
        {
            var tenantId = CurrentTenantId();
            if (tenantId == null)
            {
                TempData["Error"] = "Bu işlem sadece firma hesabı için kullanılabilir.";
                return RedirectToAction("Index");
            }

            var preference = _context.TenantMailTemplatePreferences
                .FirstOrDefault(x => x.TenantId == tenantId.Value && x.MailTemplateId == id);

            if (preference != null)
            {
                preference.IsHidden = false;
                _context.SaveChanges();
            }

            TempData["Success"] = "Sistem şablonu tekrar aktif edildi.";
            return RedirectToAction("Index");
        }
    }
}
