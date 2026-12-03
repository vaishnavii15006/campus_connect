using CampusConnect.Shared;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.Controllers;

[RequireRole(AppRoles.Admin)]
public class AdmissionsController(
    IStudentService studentService,
    IRepository<Department> departmentRepository,
    ICsvService csvService) : Controller
{
    [HttpGet("admissions/apply")]
    public async Task<IActionResult> Apply(CancellationToken ct)
    {
        var vm = new AdmissionFormViewModel
        {
            Departments = await GetDepartmentItemsAsync(ct)
        };
        return View(vm);
    }

    [HttpPost("admissions/apply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(AdmissionFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.Departments = await GetDepartmentItemsAsync(ct);
            return View(model);
        }

        var student = await studentService.AdmitStudentAsync(model, ct);
        TempData["SuccessMessage"] = $"Admission confirmed for {student.FullName} (Roll: {student.RollNumber}).";
        return RedirectToAction("ByRoll", "Students", new { rollNumber = student.RollNumber });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCsv(IFormFile? csvFile, int defaultDepartmentId, CancellationToken ct)
    {
        if (csvFile is null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a valid CSV file.";
            return RedirectToAction(nameof(Apply));
        }

        await using var stream = csvFile.OpenReadStream();
        var records = await csvService.ParseAdmissionsCsvAsync(stream, defaultDepartmentId);
        int imported = 0;
        foreach (var item in records)
        {
            if (await studentService.IsEmailAvailableAsync(item.Email, ct) &&
                await studentService.IsRollNumberAvailableAsync(item.RollNumber, ct))
            {
                await studentService.AdmitStudentAsync(item, ct);
                imported++;
            }
        }

        TempData["SuccessMessage"] = $"Imported {imported} new student admission(s) from CSV.";
        return RedirectToAction("Index", "Students");
    }

    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> IsEmailAvailable(string email, CancellationToken ct)
    {
        var available = await studentService.IsEmailAvailableAsync(email, ct);
        return Json(available);
    }

    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> IsRollNumberAvailable(string rollNumber, CancellationToken ct)
    {
        var available = await studentService.IsRollNumberAvailableAsync(rollNumber, ct);
        return Json(available);
    }

    private async Task<IEnumerable<SelectListItem>> GetDepartmentItemsAsync(CancellationToken ct)
    {
        var depts = await departmentRepository.GetAllAsync(ct);
        return depts.OrderBy(d => d.Name).Select(d => new SelectListItem(d.Name, d.Id.ToString()));
    }
}
