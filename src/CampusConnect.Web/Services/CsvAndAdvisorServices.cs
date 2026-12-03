using System.Text;
using System.Text.RegularExpressions;
using CampusConnect.Web.ViewModels;

namespace CampusConnect.Web.Services;

public interface ICsvService
{
    byte[] ExportAttendanceShortageCsv(IEnumerable<AttendanceShortageItemViewModel> rows);
    Task<IReadOnlyList<AdmissionFormViewModel>> ParseAdmissionsCsvAsync(Stream csvStream, int defaultDepartmentId);
}

/// <summary>
/// File I/O service using StreamReader/StreamWriter for CSV import &amp; export (M1 File I/O requirement).
/// </summary>
public class CsvService : ICsvService
{
    public byte[] ExportAttendanceShortageCsv(IEnumerable<AttendanceShortageItemViewModel> rows)
    {
        using var memory = new MemoryStream();
        using (var writer = new StreamWriter(memory, new UTF8Encoding(true), leaveOpen: true))
        {
            writer.WriteLine("RollNumber,StudentName,Department,CourseCode,CourseTitle,Attended,Total,Percentage,Status");
            foreach (var r in rows)
            {
                writer.WriteLine(
                    $"{Escape(r.RollNumber)},{Escape(r.StudentName)},{Escape(r.DepartmentCode)},{Escape(r.CourseCode)},{Escape(r.CourseTitle)},{r.AttendedClasses},{r.TotalClasses},{r.Percentage:F2}%,{Escape(r.StatusLabel)}");
            }
            writer.Flush();
        }
        return memory.ToArray();
    }

    public async Task<IReadOnlyList<AdmissionFormViewModel>> ParseAdmissionsCsvAsync(Stream csvStream, int defaultDepartmentId)
    {
        var results = new List<AdmissionFormViewModel>();
        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

        string? line;
        bool isHeader = true;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (isHeader && line.StartsWith("RollNumber", StringComparison.OrdinalIgnoreCase))
            {
                isHeader = false;
                continue;
            }
            isHeader = false;

            var parts = line.Split(',');
            if (parts.Length < 4)
                continue;

            results.Add(new AdmissionFormViewModel
            {
                RollNumber = parts[0].Trim().ToUpperInvariant(),
                FullName = parts[1].Trim(),
                Email = parts[2].Trim().ToLowerInvariant(),
                PhoneNumber = parts.Length > 3 ? parts[3].Trim() : "9000000000",
                DateOfBirth = parts.Length > 4 && DateTime.TryParse(parts[4].Trim(), out var dob) ? dob : new DateTime(2006, 5, 10),
                AdmissionDate = DateTime.UtcNow.Date,
                DepartmentId = defaultDepartmentId,
                CurrentSemester = parts.Length > 5 && int.TryParse(parts[5].Trim(), out var sem) ? sem : 1,
                EntranceScore = parts.Length > 6 && decimal.TryParse(parts[6].Trim(), out var score) ? score : 80m
            });
        }

        return results;
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}

public sealed record AdvisorResponse(
    string Answer,
    IReadOnlyList<string> HandbookCitations,
    bool HasLiveStudentData,
    string? RollNumber);

public interface IRagAdvisorService
{
    Task<AdvisorResponse> AskAsync(string question, string? rollNumber, CancellationToken ct = default);
}

/// <summary>
/// Grounded RAG Advisor combining docs/StudentHandbook.md policy retrieval with live student attendance &amp; GPA.
/// </summary>
public partial class RagAdvisorService(
    IAttendanceService attendanceService,
    IStudentService studentService,
    IWebHostEnvironment env) : IRagAdvisorService
{
    [GeneratedRegex(@"[A-Za-z]{2,4}\d{4,}", RegexOptions.IgnoreCase)]
    private static partial Regex RollInQuestionRegex();

    public async Task<AdvisorResponse> AskAsync(string question, string? rollNumber, CancellationToken ct = default)
    {
        var extractedRoll = !string.IsNullOrWhiteSpace(rollNumber)
            ? rollNumber.Trim().ToUpperInvariant()
            : RollInQuestionRegex().Match(question ?? string.Empty).Value.ToUpperInvariant();

        var citations = RetrieveHandbookSnippets(question ?? string.Empty);

        var sb = new StringBuilder();
        bool hasLive = false;

        if (!string.IsNullOrWhiteSpace(extractedRoll))
        {
            var summary = await attendanceService.GetStudentAttendanceSummaryAsync(extractedRoll, ct);
            var student = await studentService.GetStudentByRollAsync(extractedRoll, ct);
            if (summary is not null && student is not null)
            {
                hasLive = true;
                var gpa = AcademicGrading.ComputeWeightedGpa(student.Results);

                sb.AppendLine($"**Student:** {summary.FullName} (`{summary.RollNumber}` · Dept `{summary.DepartmentCode}`)");
                sb.AppendLine($"**Overall Attendance:** {summary.OverallPercentage:F2}% | **Current GPA:** {gpa:F2} | **Fee Cleared:** {(student.FeeCleared ? "Yes" : "No (Pending)")}");
                sb.AppendLine($"**Exam Eligibility:** {(summary.IsEligibleForExams ? "ELIGIBLE" : "NOT ELIGIBLE")} — {summary.EligibilityReason}");
                sb.AppendLine();
                sb.AppendLine("**Course-wise Breakdown:**");
                foreach (var c in summary.Courses)
                {
                    var badge = c.MeetsMinimum75 ? "Eligible (>=75%)" : c.Percentage >= 65 ? "Condonation Needed (65-74%)" : "Shortage (<65%)";
                    sb.AppendLine($"- `{c.CourseCode}` {c.CourseTitle}: {c.AttendedClasses}/{c.TotalClasses} (**{c.Percentage:F1}%**) — {badge}");
                }
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine($"No student record found for Roll Number `{extractedRoll}`.");
                sb.AppendLine();
            }
        }
        else
        {
            sb.AppendLine("_Tip: Include a Roll Number (e.g., `CS2024001` or `CS2024002`) to check live attendance and exam eligibility._");
            sb.AppendLine();
        }

        sb.AppendLine("**Policy Grounding (Student Handbook & Exam Manual):**");
        foreach (var cite in citations)
        {
            sb.AppendLine($"> {cite}");
        }

        return new AdvisorResponse(sb.ToString(), citations, hasLive, string.IsNullOrWhiteSpace(extractedRoll) ? null : extractedRoll);
    }

    private IReadOnlyList<string> RetrieveHandbookSnippets(string question)
    {
        var localDocs = Path.Combine(env.ContentRootPath, "docs");
        var repoDocs = Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "..", "docs"));
        var docsDir = Directory.Exists(localDocs) ? localDocs : repoDocs;
        if (!Directory.Exists(docsDir))
        {
            return
            [
                "StudentHandbook.md: Minimum 75% attendance in each enrolled course is mandatory for exam eligibility; 65%-74.99% requires Dean medical condonation; below 65% is debarred."
            ];
        }

        var queryTerms = question
            .ToLowerInvariant()
            .Split([' ', '?', '.', ',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2)
            .ToHashSet();

        var scored = new List<(int Score, string Text)>();
        foreach (var file in Directory.EnumerateFiles(docsDir, "*.md"))
        {
            var name = Path.GetFileName(file);
            if (name.StartsWith("COPILOT", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("RESPONSIBLE", StringComparison.OrdinalIgnoreCase))
                continue;

            var paragraphs = File.ReadAllText(file)
                .Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries);

            foreach (var p in paragraphs)
            {
                var clean = p.Replace("\r\n", " ").Replace("\n", " ").Trim();
                if (clean.Length < 25) continue;

                var lower = clean.ToLowerInvariant();
                int score = queryTerms.Count(term => lower.Contains(term));
                if (lower.Contains("75%") || lower.Contains("eligib") || lower.Contains("attendance"))
                    score += 1;

                scored.Add((score, $"[{name}] {clean}"));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .Take(3)
            .Select(x => x.Text)
            .ToList();
    }
}
