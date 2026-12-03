using CampusConnect.Shared;
using CampusConnect.Web.Data;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;

namespace CampusConnect.Web.Controllers;

public class HomeController(
    CampusConnectDbContext db,
    IStudentService studentService,
    IAttendanceService attendanceService,
    IFeatureManager featureManager,
    IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var role = UserSessionHelper.GetCurrentRole(HttpContext);
        var ownRoll = UserSessionHelper.GetCurrentStudentRoll(HttpContext);
        var feeFlag = await featureManager.IsEnabledAsync(FeatureFlags.OnlineFeePayment);

        var allStudents = await studentService.SearchStudentsAsync(null, null, ct);
        var shortages = await attendanceService.GetAttendanceReportAsync(null, 75.0, ct);

        if (string.Equals(role, AppRoles.Student, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(ownRoll))
        {
            var myStudent = allStudents.Where(s => s.RollNumber.Equals(ownRoll, StringComparison.OrdinalIgnoreCase)).ToList();
            var myShortages = shortages.Where(s => s.RollNumber.Equals(ownRoll, StringComparison.OrdinalIgnoreCase)).ToList();
            var myId = myStudent.FirstOrDefault()?.Id ?? -1;

            var myNotifications = await db.StudentNotifications
                .AsNoTracking()
                .Where(n => n.StudentId == myId)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Take(5)
                .ToListAsync(ct);

            return View(new DashboardViewModel
            {
                TotalStudents = 1,
                TotalCourses = await db.Enrolments.CountAsync(e => e.StudentId == myId, ct),
                TotalDepartments = 1,
                ShortageCount = myShortages.Count,
                OnlineFeePaymentEnabled = feeFlag,
                AcademicTerm = configuration["CampusConnect:AcademicTerm"] ?? "Fall 2026",
                TopStudents = myStudent,
                RecentShortages = myShortages,
                RecentNotifications = myNotifications
            });
        }

        var notifications = await db.StudentNotifications
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(5)
            .ToListAsync(ct);

        var vm = new DashboardViewModel
        {
            TotalStudents = allStudents.Count,
            TotalCourses = await db.Courses.CountAsync(ct),
            TotalDepartments = await db.Departments.CountAsync(ct),
            ShortageCount = shortages.Count,
            OnlineFeePaymentEnabled = feeFlag,
            AcademicTerm = configuration["CampusConnect:AcademicTerm"] ?? "Fall 2026",
            TopStudents = allStudents.OrderByDescending(s => s.Gpa).Take(5).ToList(),
            RecentShortages = shortages.Take(5).ToList(),
            RecentNotifications = notifications
        };

        return View(vm);
    }

    public IActionResult Error() => View();
}
