using CampusConnect.Shared.Contracts;
using CampusConnect.Shared.Events;
using CampusConnect.Shared.Messaging;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.ViewModels;

namespace CampusConnect.Web.Services;

public interface IAttendanceService
{
    Task<AttendanceMarkViewModel> PrepareAttendanceSheetAsync(int courseId, DateTime date, CancellationToken ct = default);
    Task SaveDailyAttendanceAsync(AttendanceMarkViewModel model, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceShortageItemViewModel>> GetAttendanceReportAsync(int? departmentId = null, double maxPercentage = 75.0, CancellationToken ct = default);
    Task<StudentAttendanceSummaryDto?> GetStudentAttendanceSummaryAsync(string rollNumber, CancellationToken ct = default);
}

public class AttendanceService(
    IAttendanceRepository attendanceRepository,
    ICourseRepository courseRepository,
    IStudentRepository studentRepository) : IAttendanceService
{
    public async Task<AttendanceMarkViewModel> PrepareAttendanceSheetAsync(int courseId, DateTime date, CancellationToken ct = default)
    {
        var course = await courseRepository.GetDetailedByIdAsync(courseId, ct)
            ?? throw new NotFoundException(nameof(Course), courseId);

        var existing = (await attendanceRepository.GetByCourseAndDateAsync(courseId, date, ct))
            .ToDictionary(a => a.StudentId);

        var rows = course.Enrolments
            .Where(e => e.Student is not null && e.Status == "Active")
            .OrderBy(e => e.Student!.RollNumber)
            .Select(e =>
            {
                existing.TryGetValue(e.StudentId, out var att);
                return new StudentAttendanceRow
                {
                    StudentId = e.StudentId,
                    RollNumber = e.Student!.RollNumber,
                    FullName = e.Student.FullName,
                    IsPresent = att?.IsPresent ?? true,
                    Remarks = att?.Remarks
                };
            })
            .ToList();

        return new AttendanceMarkViewModel
        {
            CourseId = course.Id,
            CourseTitle = $"{course.CourseCode} - {course.Title}",
            AttendanceDate = date.Date,
            Students = rows
        };
    }

    public async Task SaveDailyAttendanceAsync(AttendanceMarkViewModel model, CancellationToken ct = default)
    {
        var existing = (await attendanceRepository.GetByCourseAndDateAsync(model.CourseId, model.AttendanceDate, ct))
            .ToDictionary(a => a.StudentId);

        foreach (var row in model.Students)
        {
            if (existing.TryGetValue(row.StudentId, out var record))
            {
                record.IsPresent = row.IsPresent;
                record.Remarks = row.Remarks;
                attendanceRepository.Update(record);
            }
            else
            {
                await attendanceRepository.AddAsync(new Attendance
                {
                    CourseId = model.CourseId,
                    StudentId = row.StudentId,
                    AttendanceDate = model.AttendanceDate.Date,
                    IsPresent = row.IsPresent,
                    Remarks = row.Remarks
                }, ct);
            }
        }

        await attendanceRepository.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AttendanceShortageItemViewModel>> GetAttendanceReportAsync(
        int? departmentId = null,
        double maxPercentage = 75.0,
        CancellationToken ct = default)
    {
        var all = await attendanceRepository.GetAllWithDetailsAsync(null, ct);

        var grouped = all
            .Where(a => a.Student is not null && a.Course is not null)
            .Where(a => !departmentId.HasValue || departmentId.Value <= 0 || a.Student!.DepartmentId == departmentId.Value)
            .GroupBy(a => new
            {
                a.StudentId,
                a.Student!.RollNumber,
                a.Student.FullName,
                DeptCode = a.Student.Department?.Code ?? "-",
                a.CourseId,
                a.Course!.CourseCode,
                a.Course.Title
            })
            .Select(g =>
            {
                var total = g.Count();
                var present = g.Count(x => x.IsPresent);
                var pct = total == 0 ? 100.0 : Math.Round((double)present / total * 100.0, 2);
                return new AttendanceShortageItemViewModel
                {
                    StudentId = g.Key.StudentId,
                    RollNumber = g.Key.RollNumber,
                    StudentName = g.Key.FullName,
                    DepartmentCode = g.Key.DeptCode,
                    CourseId = g.Key.CourseId,
                    CourseCode = g.Key.CourseCode,
                    CourseTitle = g.Key.Title,
                    AttendedClasses = present,
                    TotalClasses = total,
                    Percentage = pct
                };
            })
            .Where(x => x.Percentage < maxPercentage)
            .OrderBy(x => x.Percentage)
            .ThenBy(x => x.RollNumber)
            .ToList();

        return grouped;
    }

    public async Task<StudentAttendanceSummaryDto?> GetStudentAttendanceSummaryAsync(string rollNumber, CancellationToken ct = default)
    {
        var student = await studentRepository.GetByRollNumberAsync(rollNumber.Trim().ToUpperInvariant(), ct);
        if (student is null)
            return null;

        var courseBreakdown = student.Attendances
            .Where(a => a.Course is not null)
            .GroupBy(a => new { a.CourseId, a.Course!.CourseCode, a.Course.Title })
            .Select(g =>
            {
                var total = g.Count();
                var attended = g.Count(x => x.IsPresent);
                var pct = total == 0 ? 100.0 : Math.Round((double)attended / total * 100.0, 2);
                return new AttendanceCourseSummaryDto(
                    g.Key.CourseCode,
                    g.Key.Title,
                    attended,
                    total,
                    pct,
                    pct >= 75.0);
            })
            .ToList();

        var totalAll = courseBreakdown.Sum(c => c.TotalClasses);
        var attendedAll = courseBreakdown.Sum(c => c.AttendedClasses);
        var overallPct = totalAll == 0 ? 100.0 : Math.Round((double)attendedAll / totalAll * 100.0, 2);

        var hasCourseShortage = courseBreakdown.Any(c => c.Percentage < 75.0);
        var hasCondonation = courseBreakdown.Any(c => c.Percentage is >= 65.0 and < 75.0) && courseBreakdown.All(c => c.Percentage >= 65.0);
        var isEligible = !hasCourseShortage && student.FeeCleared;

        var reasons = new List<string>();
        if (!student.FeeCleared) reasons.Add("Pending semester fee clearance.");
        if (courseBreakdown.Any(c => c.Percentage < 65.0)) reasons.Add("Attendance below 65% in one or more courses (debarred from condonation).");
        else if (hasCondonation) reasons.Add("Attendance between 65% and 74.99% — eligible only with Dean medical condonation.");
        if (reasons.Count == 0) reasons.Add("Meets >= 75% attendance across all courses and fee clearance verified.");

        return new StudentAttendanceSummaryDto(
            student.Id,
            student.RollNumber,
            student.FullName,
            student.Department?.Code ?? "-",
            overallPct,
            isEligible,
            string.Join(" ", reasons),
            courseBreakdown);
    }
}

public sealed class ResultPublishedDomainEventArgs(Exam exam, IReadOnlyList<Result> results) : EventArgs
{
    public Exam Exam { get; } = exam;
    public IReadOnlyList<Result> Results { get; } = results;
}

public interface IExamService
{
    event EventHandler<ResultPublishedDomainEventArgs>? ResultPublished;
    Task<IReadOnlyList<Exam>> GetAllExamsAsync(CancellationToken ct = default);
    Task<Exam> CreateExamAsync(Exam exam, CancellationToken ct = default);
    Task<MarksEntryViewModel> PrepareMarksEntryAsync(int examId, CancellationToken ct = default);
    Task SaveMarksAndPublishAsync(MarksEntryViewModel model, CancellationToken ct = default);
}

public class ExamService(
    IExamRepository examRepository,
    IRepository<Result> resultRepository,
    IRepository<StudentNotification> notificationRepository,
    IIntegrationEventPublisher eventPublisher) : IExamService
{
    /// <summary>
    /// C# domain event raised whenever exam results are published (M1 delegates/events requirement).
    /// </summary>
    public event EventHandler<ResultPublishedDomainEventArgs>? ResultPublished;

    public Task<IReadOnlyList<Exam>> GetAllExamsAsync(CancellationToken ct = default) =>
        examRepository.GetAllWithCourseAndResultsAsync(ct);

    public async Task<Exam> CreateExamAsync(Exam exam, CancellationToken ct = default)
    {
        await examRepository.AddAsync(exam, ct);
        await examRepository.SaveChangesAsync(ct);
        return exam;
    }

    public async Task<MarksEntryViewModel> PrepareMarksEntryAsync(int examId, CancellationToken ct = default)
    {
        var exam = await examRepository.GetDetailedByIdAsync(examId, ct)
            ?? throw new NotFoundException(nameof(Exam), examId);

        var existingResults = exam.Results.ToDictionary(r => r.StudentId);
        var enrolledStudents = exam.Course?.Enrolments
            .Where(e => e.Student is not null && e.Status == "Active")
            .OrderBy(e => e.Student!.RollNumber)
            .ToList() ?? [];

        var rows = enrolledStudents.Select(e =>
        {
            existingResults.TryGetValue(e.StudentId, out var res);
            return new StudentMarksRow
            {
                StudentId = e.StudentId,
                RollNumber = e.Student!.RollNumber,
                FullName = e.Student.FullName,
                MarksObtained = res?.MarksObtained ?? 0m
            };
        }).ToList();

        return new MarksEntryViewModel
        {
            ExamId = exam.Id,
            ExamTitle = exam.Title,
            CourseCode = exam.Course?.CourseCode ?? "",
            CourseTitle = exam.Course?.Title ?? "",
            MaxMarks = exam.MaxMarks,
            PublishImmediately = true,
            Rows = rows
        };
    }

    public async Task SaveMarksAndPublishAsync(MarksEntryViewModel model, CancellationToken ct = default)
    {
        var exam = await examRepository.GetDetailedByIdAsync(model.ExamId, ct)
            ?? throw new NotFoundException(nameof(Exam), model.ExamId);

        var existingResults = exam.Results.ToDictionary(r => r.StudentId);
        var savedResults = new List<Result>();

        foreach (var row in model.Rows)
        {
            if (row.MarksObtained < 0 || row.MarksObtained > exam.MaxMarks)
                throw new DomainException($"Marks for {row.RollNumber} must be between 0 and {exam.MaxMarks}.");

            var (grade, gradePoints) = AcademicGrading.ComputeGrade(row.MarksObtained, exam.MaxMarks);

            if (existingResults.TryGetValue(row.StudentId, out var existing))
            {
                existing.MarksObtained = row.MarksObtained;
                existing.Grade = grade;
                existing.GradePoints = gradePoints;
                existing.RecordedAtUtc = DateTime.UtcNow;
                savedResults.Add(existing);
            }
            else
            {
                var created = new Result
                {
                    ExamId = exam.Id,
                    StudentId = row.StudentId,
                    MarksObtained = row.MarksObtained,
                    Grade = grade,
                    GradePoints = gradePoints
                };
                await resultRepository.AddAsync(created, ct);
                savedResults.Add(created);
            }
        }

        if (model.PublishImmediately)
        {
            exam.IsPublished = true;
        }

        await resultRepository.SaveChangesAsync(ct);

        if (model.PublishImmediately)
        {
            foreach (var r in savedResults)
            {
                await notificationRepository.AddAsync(new StudentNotification
                {
                    StudentId = r.StudentId,
                    Title = $"Result Published: {exam.Course?.CourseCode} {exam.Title}",
                    Message = $"Your score is {r.MarksObtained}/{exam.MaxMarks} (Grade: {r.Grade}).",
                    CreatedAtUtc = DateTime.UtcNow
                }, ct);
            }
            await notificationRepository.SaveChangesAsync(ct);

            ResultPublished?.Invoke(this, new ResultPublishedDomainEventArgs(exam, savedResults));

            var integrationEvent = new ResultPublishedEvent
            {
                ExamId = exam.Id,
                ExamTitle = exam.Title,
                CourseCode = exam.Course?.CourseCode ?? string.Empty,
                CourseTitle = exam.Course?.Title ?? string.Empty,
                StudentResults = savedResults.Select(r =>
                {
                    var row = model.Rows.FirstOrDefault(x => x.StudentId == r.StudentId);
                    return new StudentResultNotificationItem(
                        r.StudentId,
                        row?.RollNumber ?? string.Empty,
                        row?.FullName ?? string.Empty,
                        string.Empty,
                        r.MarksObtained,
                        exam.MaxMarks,
                        r.Grade);
                }).ToList()
            };

            await eventPublisher.PublishAsync("result-published", integrationEvent, ct);
        }
    }
}
