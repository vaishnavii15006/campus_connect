using CampusConnect.Shared;
using CampusConnect.Web.Data;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement.Mvc;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// M3 Feature Flag gated Online Fee Payment Portal (OnlineFeePayment).
/// </summary>
[FeatureGate(FeatureFlags.OnlineFeePayment)]
[RequireRole(AppRoles.Admin, AppRoles.Student)]
public class FeePaymentsController(CampusConnectDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var students = await db.Students.AsNoTracking().OrderBy(s => s.RollNumber).ToListAsync(ct);
        var payments = await db.FeePayments
            .AsNoTracking()
            .Include(p => p.Student)
            .OrderByDescending(p => p.PaidAtUtc)
            .Take(20)
            .ToListAsync(ct);

        var vm = new FeePaymentViewModel
        {
            Students = students.Select(s => new SelectListItem(
                $"{s.RollNumber} - {s.FullName} ({(s.FeeCleared ? "Cleared" : "Due")})",
                s.Id.ToString())),
            RecentPayments = payments
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(FeePaymentViewModel model, CancellationToken ct)
    {
        var student = await db.Students.FindAsync([model.StudentId], ct);
        if (student is null)
        {
            TempData["ErrorMessage"] = "Student not found.";
            return RedirectToAction(nameof(Index));
        }

        var payment = new FeePayment
        {
            StudentId = student.Id,
            Amount = model.Amount,
            SemesterLabel = model.SemesterLabel,
            PaymentReference = $"CC-PAY-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            PaidAtUtc = DateTime.UtcNow
        };

        db.FeePayments.Add(payment);
        student.FeeCleared = true;
        await db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = $"Online Fee Payment successful for {student.RollNumber}. Ref: {payment.PaymentReference}";
        return RedirectToAction(nameof(Index));
    }
}
