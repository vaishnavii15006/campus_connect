using CampusConnect.Shared;
using CampusConnect.Web.Data;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Web.Controllers;

public class DepartmentsController(
    CampusConnectDbContext db,
    IRepository<Department> departmentRepository) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var departments = await db.Departments
            .AsNoTracking()
            .Include(d => d.Students)
            .Include(d => d.Courses)
            .OrderBy(d => d.Code)
            .ToListAsync(ct);
        return View(departments);
    }

    [HttpGet]
    [RequireRole(AppRoles.Admin)]
    public IActionResult Create() => View(new Department());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireRole(AppRoles.Admin)]
    public async Task<IActionResult> Create(Department model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await departmentRepository.AnyAsync(d => d.Code == model.Code, ct))
        {
            ModelState.AddModelError(nameof(model.Code), $"Department code '{model.Code}' already exists.");
            return View(model);
        }

        await departmentRepository.AddAsync(model, ct);
        await departmentRepository.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Department {model.Code} - {model.Name} created.";
        return RedirectToAction(nameof(Index));
    }
}
