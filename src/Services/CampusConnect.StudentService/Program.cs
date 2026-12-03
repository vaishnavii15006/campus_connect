using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CampusConnect.Shared.Configuration;
using CampusConnect.Shared.Contracts;
using CampusConnect.Shared.Events;
using CampusConnect.Shared.Security;
using CampusConnect.StudentService.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddCampusConnectCloudConfiguration();

builder.Services.AddDbContext<StudentDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("StudentDb")));

builder.Services.AddCampusConnectJwtAuth(builder.Configuration);
builder.Services.AddHostedService<ResultPublishedConsumerWorker>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (!await db.Students.AnyAsync())
        {
            db.Students.AddRange(
                new StudentRecord { RollNumber = "CS2024001", FullName = "Aarav Sharma", Email = "aarav.sharma@campusconnect.edu", DepartmentCode = "CS", DepartmentName = "Computer Science", Semester = 3, Gpa = 9.50m, FeeCleared = true },
                new StudentRecord { RollNumber = "CS2024002", FullName = "Priya Patel", Email = "priya.patel@campusconnect.edu", DepartmentCode = "CS", DepartmentName = "Computer Science", Semester = 3, Gpa = 7.50m, FeeCleared = true },
                new StudentRecord { RollNumber = "EC2024001", FullName = "Rohan Verma", Email = "rohan.verma@campusconnect.edu", DepartmentCode = "EC", DepartmentName = "Electronics & Comm", Semester = 3, Gpa = 7.00m, FeeCleared = false }
            );
            for (int i = 0; i < 10; i++)
            {
                db.Attendances.Add(new AttendanceRecord { RollNumber = "CS2024001", CourseCode = "CS301", CourseTitle = "Data Structures", AttendanceDate = DateTime.UtcNow.Date.AddDays(-i), IsPresent = i != 2 });
                db.Attendances.Add(new AttendanceRecord { RollNumber = "CS2024002", CourseCode = "CS301", CourseTitle = "Data Structures", AttendanceDate = DateTime.UtcNow.Date.AddDays(-i), IsPresent = i < 6 });
                db.Attendances.Add(new AttendanceRecord { RollNumber = "EC2024001", CourseCode = "EC301", CourseTitle = "Digital Signal Processing", AttendanceDate = DateTime.UtcNow.Date.AddDays(-i), IsPresent = i < 7 });
            }
            await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "StudentService DB initialization skipped (SQL Server unreachable).");
    }
}

app.UseCampusConnectSecurityHeaders();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/students", async (StudentDbContext db, string? q, string? dept) =>
{
    var query = db.Students.AsNoTracking().AsQueryable();
    if (!string.IsNullOrWhiteSpace(dept))
        query = query.Where(s => s.DepartmentCode == dept.ToUpperInvariant());
    if (!string.IsNullOrWhiteSpace(q))
        query = query.Where(s => s.FullName.Contains(q) || s.RollNumber.Contains(q));

    var list = await query.OrderBy(s => s.RollNumber)
        .Select(s => new StudentDto(s.Id, s.RollNumber, s.FullName, s.Email, s.DepartmentCode, s.DepartmentName, s.Semester, s.Gpa, s.FeeCleared))
        .ToListAsync();
    return Results.Ok(list);
}).RequireAuthorization("AllCampusUsers");

app.MapGet("/api/students/{rollNumber}", async (string rollNumber, StudentDbContext db) =>
{
    var roll = rollNumber.Trim().ToUpperInvariant();
    var s = await db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.RollNumber == roll);
    return s is null
        ? Results.NotFound()
        : Results.Ok(new StudentDto(s.Id, s.RollNumber, s.FullName, s.Email, s.DepartmentCode, s.DepartmentName, s.Semester, s.Gpa, s.FeeCleared));
}).RequireAuthorization("AllCampusUsers");

app.MapPost("/api/students", async (CreateStudentRequest req, StudentDbContext db) =>
{
    var context = new ValidationContext(req);
    var errors = new List<ValidationResult>();
    if (!Validator.TryValidateObject(req, context, errors, true))
        return Results.ValidationProblem(errors.ToDictionary(e => e.MemberNames.FirstOrDefault() ?? "error", e => new[] { e.ErrorMessage ?? "Invalid" }));

    var roll = req.RollNumber.Trim().ToUpperInvariant();
    if (await db.Students.AnyAsync(s => s.RollNumber == roll || s.Email == req.Email))
        return Results.Conflict(new { error = "RollNumber or Email already exists." });

    var entity = new StudentRecord
    {
        RollNumber = roll,
        FullName = req.FullName.Trim(),
        Email = req.Email.Trim().ToLowerInvariant(),
        DepartmentCode = req.DepartmentCode.Trim().ToUpperInvariant(),
        DepartmentName = req.DepartmentName.Trim(),
        Semester = req.Semester,
        FeeCleared = true
    };
    db.Students.Add(entity);
    await db.SaveChangesAsync();
    return Results.Created($"/api/students/{entity.RollNumber}", entity);
}).RequireAuthorization("AdminOnly");

app.MapGet("/api/students/{rollNumber}/attendance-summary", async (string rollNumber, StudentDbContext db) =>
{
    var roll = rollNumber.Trim().ToUpperInvariant();
    var student = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.RollNumber == roll);
    if (student is null) return Results.NotFound();

    var records = await db.Attendances.AsNoTracking().Where(a => a.RollNumber == roll).ToListAsync();
    var breakdown = records.GroupBy(a => new { a.CourseCode, a.CourseTitle })
        .Select(g =>
        {
            var total = g.Count();
            var att = g.Count(x => x.IsPresent);
            var pct = total == 0 ? 100.0 : Math.Round((double)att / total * 100.0, 2);
            return new AttendanceCourseSummaryDto(g.Key.CourseCode, g.Key.CourseTitle, att, total, pct, pct >= 75.0);
        }).ToList();

    var totalAll = breakdown.Sum(c => c.TotalClasses);
    var attAll = breakdown.Sum(c => c.AttendedClasses);
    var overall = totalAll == 0 ? 100.0 : Math.Round((double)attAll / totalAll * 100.0, 2);
    var eligible = breakdown.All(c => c.MeetsMinimum75) && student.FeeCleared;
    var reason = eligible
        ? "Meets >= 75% attendance and fee clearance."
        : !student.FeeCleared ? "Pending semester fee clearance." : "Attendance below 75% in one or more courses.";

    return Results.Ok(new StudentAttendanceSummaryDto(student.Id, student.RollNumber, student.FullName, student.DepartmentCode, overall, eligible, reason, breakdown));
}).RequireAuthorization("AllCampusUsers");

app.MapGet("/api/students/{rollNumber}/notifications", async (string rollNumber, StudentDbContext db) =>
{
    var roll = rollNumber.Trim().ToUpperInvariant();
    var items = await db.Notifications.AsNoTracking()
        .Where(n => n.RollNumber == roll)
        .OrderByDescending(n => n.CreatedAtUtc)
        .ToListAsync();
    return Results.Ok(items);
}).RequireAuthorization("AllCampusUsers");

app.MapGet("/health", () => Results.Ok(new { service = "StudentService", status = "Healthy" }));

app.Run();

public sealed record CreateStudentRequest(
    [Required, RegularExpression(@"^[A-Z]{2,4}\d{4,}$")] string RollNumber,
    [Required, StringLength(120)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(10)] string DepartmentCode,
    [Required, StringLength(100)] string DepartmentName,
    [Range(1, 8)] int Semester);

/// <summary>
/// Consumes ResultPublishedEvent from Azure Service Bus to create student notifications.
/// </summary>
public sealed class ResultPublishedConsumerWorker(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<ResultPublishedConsumerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var conn = configuration["ServiceBus:ConnectionString"] ?? configuration.GetConnectionString("ServiceBus");
        if (string.IsNullOrWhiteSpace(conn))
        {
            logger.LogInformation("ServiceBus connection string not set; ResultPublishedConsumerWorker running in idle mode.");
            return;
        }

        await using var client = new ServiceBusClient(conn);
        await using var processor = client.CreateProcessor("result-published", new ServiceBusProcessorOptions());

        processor.ProcessMessageAsync += async args =>
        {
            var evt = JsonSerializer.Deserialize<ResultPublishedEvent>(args.Message.Body.ToString());
            if (evt is not null)
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>();
                foreach (var item in evt.StudentResults)
                {
                    db.Notifications.Add(new NotificationRecord
                    {
                        RollNumber = item.RollNumber,
                        Title = $"Result Published: {evt.CourseCode} {evt.ExamTitle}",
                        Message = $"Marks: {item.MarksObtained}/{item.MaxMarks}, Grade: {item.Grade}"
                    });
                }
                await db.SaveChangesAsync(stoppingToken);
            }
            await args.CompleteMessageAsync(args.Message, stoppingToken);
        };

        processor.ProcessErrorAsync += args =>
        {
            logger.LogError(args.Exception, "ServiceBus consumer error.");
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
