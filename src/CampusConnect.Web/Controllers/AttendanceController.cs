using CampusConnect.Shared;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.Controllers;

[RequireRole(AppRoles.Admin, AppRoles.Faculty)]
public class AttendanceController(
    IAttendanceService attendanceService,
    ICourseService courseService,
    IRepository<Department> departmentRepository,
    ICsvService csvService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Mark(int? courseId, DateTime? date, CancellationToken ct)
    {
        var courses = await courseService.GetAllCoursesAsync(ct);
        var selectedCourseId = courseId ?? courses.FirstOrDefault()?.Id ?? 0;
        var targetDate = (date ?? DateTime.UtcNow.Date).Date;

        var vm = selectedCourseId > 0
            ? await attendanceService.PrepareAttendanceSheetAsync(selectedCourseId, targetDate, ct)
            : new AttendanceMarkViewModel { AttendanceDate = targetDate };

        vm.Courses = courses.Select(c => new SelectListItem($"{c.CourseCode} - {c.Title}", c.Id.ToString(), c.Id == selectedCourseId));
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Mark(AttendanceMarkViewModel model, CancellationToken ct)
    {
        await attendanceService.SaveDailyAttendanceAsync(model, ct);
        TempData["SuccessMessage"] = $"Attendance saved for {model.AttendanceDate:yyyy-MM-dd}.";
        return RedirectToAction(nameof(ShortageReport));
    }

    [HttpGet("attendance/shortage-report")]
    public async Task<IActionResult> ShortageReport(int? departmentId, double threshold = 75.0, CancellationToken ct = default)
    {
        var depts = await departmentRepository.GetAllAsync(ct);
        ViewBag.Departments = depts.Select(d => new SelectListItem($"{d.Code} - {d.Name}", d.Id.ToString(), d.Id == departmentId));
        ViewBag.Threshold = threshold;
        ViewBag.DepartmentId = departmentId;

        var rows = await attendanceService.GetAttendanceReportAsync(departmentId, threshold, ct);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> FilterShortageAjax(int? departmentId, double threshold = 75.0, CancellationToken ct = default)
    {
        var rows = await attendanceService.GetAttendanceReportAsync(departmentId, threshold, ct);
        return PartialView("_ShortageTablePartial", rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportShortageCsv(int? departmentId, double threshold = 75.0, CancellationToken ct = default)
    {
        var rows = await attendanceService.GetAttendanceReportAsync(departmentId, threshold, ct);
        var bytes = csvService.ExportAttendanceShortageCsv(rows);
        return File(bytes, "text/csv", $"AttendanceShortage_{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
