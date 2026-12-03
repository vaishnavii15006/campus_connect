using CampusConnect.Shared;
using CampusConnect.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Web.Controllers;

public class AccountController(CampusConnectDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Login(CancellationToken ct)
    {
        var students = await db.Students
            .AsNoTracking()
            .OrderBy(s => s.RollNumber)
            .Select(s => new { s.RollNumber, s.FullName })
            .ToListAsync(ct);

        ViewBag.Students = students;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchRole(string role, string? userName, string? rollNumber, string? returnUrl, CancellationToken ct)
    {
        var validRole = role is AppRoles.Admin or AppRoles.Faculty or AppRoles.Student
            ? role
            : AppRoles.Student;

        string? resolvedRoll = null;
        string displayUser;

        if (validRole == AppRoles.Student)
        {
            resolvedRoll = string.IsNullOrWhiteSpace(rollNumber) ? "CS2024001" : rollNumber.Trim().ToUpperInvariant();
            var student = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.RollNumber == resolvedRoll, ct);
            displayUser = !string.IsNullOrWhiteSpace(userName)
                ? userName.Trim()
                : student?.FullName ?? resolvedRoll;
        }
        else
        {
            displayUser = string.IsNullOrWhiteSpace(userName)
                ? (validRole == AppRoles.Admin ? "Dr. Admin Registrar" : "Prof. Kavita Menon")
                : userName.Trim();
        }

        HttpContext.Session.SetString("UserRole", validRole);
        HttpContext.Session.SetString("UserName", displayUser);

        var cookieOpts = new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddDays(7),
            HttpOnly = true,
            SameSite = SameSiteMode.Lax
        };

        Response.Cookies.Append("cc_last_role", validRole, cookieOpts);
        Response.Cookies.Append("cc_user_name", displayUser, cookieOpts);

        if (resolvedRoll is not null)
        {
            HttpContext.Session.SetString("StudentRollNumber", resolvedRoll);
            Response.Cookies.Append("cc_roll_number", resolvedRoll, cookieOpts);
        }
        else
        {
            HttpContext.Session.Remove("StudentRollNumber");
            Response.Cookies.Delete("cc_roll_number");
        }

        TempData["SuccessMessage"] = $"Signed in as {displayUser} ({validRole}).";
        return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        Response.Cookies.Delete("cc_last_role");
        Response.Cookies.Delete("cc_user_name");
        Response.Cookies.Delete("cc_roll_number");
        TempData["SuccessMessage"] = "Signed out of CampusConnect session.";
        return RedirectToAction("Index", "Home");
    }
}
