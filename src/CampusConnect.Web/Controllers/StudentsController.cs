using CampusConnect.Shared;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.Controllers;

public class StudentsController(
    IStudentService studentService,
    IRepository<Department> departmentRepository) : Controller
{
    [HttpGet]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> Index(string? q, int? departmentId, CancellationToken ct)
    {
        var depts = await departmentRepository.GetAllAsync(ct);
        ViewBag.Departments = depts.Select(d => new SelectListItem($"{d.Code} - {d.Name}", d.Id.ToString(), d.Id == departmentId));
        ViewBag.Query = q;
        ViewBag.DepartmentId = departmentId;

        if (departmentId.HasValue)
        {
            Response.Cookies.Append("cc_dept_filter", departmentId.Value.ToString(), new CookieOptions { Expires = DateTimeOffset.UtcNow.AddDays(3) });
        }

        var students = await studentService.SearchStudentsAsync(q, departmentId, ct);
        return View(students);
    }

    [HttpGet]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> SearchAjax(string? q, int? departmentId, CancellationToken ct)
    {
        var students = await studentService.SearchStudentsAsync(q, departmentId, ct);
        return PartialView("_StudentTablePartial", students);
    }

    [HttpGet("students/department/{deptCode:alpha:minlength(2)}")]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> ByDepartment(string deptCode, CancellationToken ct)
    {
        var depts = await departmentRepository.FindAsync(d => d.Code == deptCode.ToUpperInvariant(), ct);
        var dept = depts.FirstOrDefault() ?? throw new NotFoundException(nameof(Department), deptCode);

        var students = await studentService.SearchStudentsAsync(null, dept.Id, ct);
        ViewBag.Departments = (await departmentRepository.GetAllAsync(ct))
            .Select(d => new SelectListItem($"{d.Code} - {d.Name}", d.Id.ToString(), d.Id == dept.Id));
        ViewBag.DepartmentId = dept.Id;
        return View("Index", students);
    }

    [HttpGet("students/my-transcript")]
    public IActionResult MyTranscript()
    {
        var roll = UserSessionHelper.GetCurrentStudentRoll(HttpContext) ?? "CS2024001";
        return RedirectToAction(nameof(ByRoll), new { rollNumber = roll });
    }

    [HttpGet("students/roll/{rollNumber:rollno}")]
    public async Task<IActionResult> ByRoll(string rollNumber, CancellationToken ct)
    {
        EnsureStudentCanAccessRoll(rollNumber);
        var student = await studentService.GetStudentByRollAsync(rollNumber.ToUpperInvariant(), ct)
            ?? throw new NotFoundException(nameof(Student), rollNumber);

        ViewBag.ComputedGpa = AcademicGrading.ComputeWeightedGpa(student.Results);
        return View("Details", student);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var student = await studentService.GetStudentDetailsAsync(id, ct)
            ?? throw new NotFoundException(nameof(Student), id);

        EnsureStudentCanAccessRoll(student.RollNumber);
        ViewBag.ComputedGpa = AcademicGrading.ComputeWeightedGpa(student.Results);
        return View(student);
    }

    private void EnsureStudentCanAccessRoll(string targetRoll)
    {
        var role = UserSessionHelper.GetCurrentRole(HttpContext);
        if (!string.Equals(role, AppRoles.Student, StringComparison.OrdinalIgnoreCase))
            return;

        var ownRoll = UserSessionHelper.GetCurrentStudentRoll(HttpContext);
        if (!string.Equals(ownRoll, targetRoll, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                $"Students can only view their own transcript ({ownRoll}). Access to '{targetRoll}' is denied.");
        }
    }
}
