using CampusConnect.Shared;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.Controllers;

[RequireRole(AppRoles.Admin, AppRoles.Faculty)]
public class ExamsController(
    IExamService examService,
    ICourseService courseService) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var exams = await examService.GetAllExamsAsync(ct);
        return View(exams);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var courses = await courseService.GetAllCoursesAsync(ct);
        ViewBag.Courses = courses.Select(c => new SelectListItem($"{c.CourseCode} - {c.Title}", c.Id.ToString()));
        return View(new Exam { ExamDate = DateTime.UtcNow.Date.AddDays(7), MaxMarks = 100 });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Exam model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var courses = await courseService.GetAllCoursesAsync(ct);
            ViewBag.Courses = courses.Select(c => new SelectListItem($"{c.CourseCode} - {c.Title}", c.Id.ToString()));
            return View(model);
        }

        await examService.CreateExamAsync(model, ct);
        TempData["SuccessMessage"] = $"Exam '{model.Title}' scheduled.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EnterMarks(int id, CancellationToken ct)
    {
        var vm = await examService.PrepareMarksEntryAsync(id, ct);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnterMarks(MarksEntryViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        await examService.SaveMarksAndPublishAsync(model, ct);
        TempData["SuccessMessage"] = model.PublishImmediately
            ? "Marks saved, grades computed, and ResultPublished notifications sent!"
            : "Marks saved as draft.";

        return RedirectToAction(nameof(Index));
    }
}
