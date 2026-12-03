using CampusConnect.Shared;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.Controllers;

public class CoursesController(
    ICourseService courseService,
    IStudentRepository studentRepository,
    IRepository<Department> departmentRepository) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var courses = await courseService.GetAllCoursesAsync(ct);
        return View(courses);
    }

    [HttpGet]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var depts = await departmentRepository.GetAllAsync(ct);
        ViewBag.Departments = depts.Select(d => new SelectListItem(d.Name, d.Id.ToString()));
        return View(new Course());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> Create(Course model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var depts = await departmentRepository.GetAllAsync(ct);
            ViewBag.Departments = depts.Select(d => new SelectListItem(d.Name, d.Id.ToString()));
            return View(model);
        }

        await courseService.CreateCourseAsync(model, ct);
        TempData["SuccessMessage"] = $"Course {model.CourseCode} created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> Enrolments(int id, CancellationToken ct)
    {
        var course = await courseService.GetCourseDetailsAsync(id, ct)
            ?? throw new NotFoundException(nameof(Course), id);

        var enrolledIds = course.Enrolments.Select(e => e.StudentId).ToHashSet();
        var allStudents = await studentRepository.GetAllAsync(ct);

        var vm = new EnrolmentManageViewModel
        {
            CourseId = course.Id,
            CourseCode = course.CourseCode,
            CourseTitle = course.Title,
            EnrolledStudents = course.Enrolments
                .Where(e => e.Student is not null)
                .Select(e => e.Student!)
                .OrderBy(s => s.RollNumber)
                .ToList(),
            AvailableStudents = allStudents
                .Where(s => !enrolledIds.Contains(s.Id))
                .OrderBy(s => s.RollNumber)
                .Select(s => new SelectListItem($"{s.RollNumber} - {s.FullName}", s.Id.ToString()))
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> EnrolStudent(int courseId, int selectedStudentId, CancellationToken ct)
    {
        await courseService.EnrolStudentAsync(selectedStudentId, courseId, ct);
        TempData["SuccessMessage"] = "Student enrolled in course successfully.";
        return RedirectToAction(nameof(Enrolments), new { id = courseId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireRole(AppRoles.Admin, AppRoles.Faculty)]
    public async Task<IActionResult> DropStudent(int courseId, int studentId, CancellationToken ct)
    {
        await courseService.DropEnrolmentAsync(studentId, courseId, ct);
        TempData["SuccessMessage"] = "Student dropped from course.";
        return RedirectToAction(nameof(Enrolments), new { id = courseId });
    }
}
