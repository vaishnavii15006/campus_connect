using CampusConnect.Shared.Contracts;
using CampusConnect.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusConnect.Web.Controllers;

public class AdvisorController(
    IRagAdvisorService advisorService,
    IAttendanceService attendanceService,
    IStudentService studentService) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] AdvisorQuestionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { error = "Question is required." });

        var response = await advisorService.AskAsync(request.Question, request.RollNumber, ct);
        return Ok(response);
    }

    /// <summary>
    /// REST endpoint exposed for MCP Server / Foundry Agent integration.
    /// </summary>
    [HttpGet("/api/mvc/students/{rollNumber}/attendance")]
    public async Task<IActionResult> GetStudentAttendanceApi(string rollNumber, CancellationToken ct)
    {
        var summary = await attendanceService.GetStudentAttendanceSummaryAsync(rollNumber, ct);
        return summary is null ? NotFound(new { error = $"Student '{rollNumber}' not found." }) : Ok(summary);
    }

    /// <summary>
    /// REST endpoint exposed for MCP Server / Foundry Agent integration.
    /// </summary>
    [HttpGet("/api/mvc/exams/eligibility/{rollNumber}")]
    public async Task<IActionResult> GetExamEligibilityApi(string rollNumber, CancellationToken ct)
    {
        var summary = await attendanceService.GetStudentAttendanceSummaryAsync(rollNumber, ct);
        var student = await studentService.GetStudentByRollAsync(rollNumber.Trim().ToUpperInvariant(), ct);
        if (summary is null || student is null)
            return NotFound(new { error = $"Student '{rollNumber}' not found." });

        var gpa = AcademicGrading.ComputeWeightedGpa(student.Results);
        var reasons = new List<string> { summary.EligibilityReason };

        var dto = new ExamEligibilityDto(
            summary.RollNumber,
            summary.FullName,
            summary.OverallPercentage,
            gpa,
            student.FeeCleared,
            summary.IsEligibleForExams,
            summary.IsEligibleForExams ? "ELIGIBLE" : "NOT ELIGIBLE",
            reasons,
            summary.Courses);

        return Ok(dto);
    }
}

public sealed record AdvisorQuestionRequest(string Question, string? RollNumber);
