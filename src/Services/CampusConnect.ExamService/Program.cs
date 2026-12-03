using CampusConnect.ExamService.Data;
using CampusConnect.Shared.Configuration;
using CampusConnect.Shared.Contracts;
using CampusConnect.Shared.Events;
using CampusConnect.Shared.Messaging;
using CampusConnect.Shared.Security;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddCampusConnectCloudConfiguration();

builder.Services.AddDbContext<ExamDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ExamDb")));

builder.Services.AddSingleton<IIntegrationEventPublisher, AzureServiceBusPublisher>();
builder.Services.AddCampusConnectJwtAuth(builder.Configuration);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ExamDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (!await db.Exams.AnyAsync())
        {
            var e1 = new ExamRecord { Title = "Mid-Term Assessment", CourseCode = "CS301", CourseTitle = "Data Structures & Algorithms", Credits = 4, MaxMarks = 100, IsPublished = true };
            var e2 = new ExamRecord { Title = "Mid-Term Assessment", CourseCode = "EC301", CourseTitle = "Digital Signal Processing", Credits = 4, MaxMarks = 100, IsPublished = true };
            db.Exams.AddRange(e1, e2);
            await db.SaveChangesAsync();

            db.Results.AddRange(
                new ResultRecord { ExamId = e1.Id, RollNumber = "CS2024001", StudentName = "Aarav Sharma", MarksObtained = 92, Grade = "O", GradePoints = 10.0m },
                new ResultRecord { ExamId = e1.Id, RollNumber = "CS2024002", StudentName = "Priya Patel", MarksObtained = 74, Grade = "A", GradePoints = 8.0m },
                new ResultRecord { ExamId = e2.Id, RollNumber = "EC2024001", StudentName = "Rohan Verma", MarksObtained = 62, Grade = "B+", GradePoints = 7.0m }
            );
            await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "ExamService DB initialization skipped (SQL Server unreachable).");
    }
}

app.UseCampusConnectSecurityHeaders();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/exams", async (ExamDbContext db) =>
    Results.Ok(await db.Exams.AsNoTracking().OrderByDescending(e => e.ExamDate).ToListAsync()))
    .RequireAuthorization("AllCampusUsers");

app.MapGet("/api/results/student/{rollNumber}", async (string rollNumber, ExamDbContext db) =>
{
    var roll = rollNumber.Trim().ToUpperInvariant();
    var list = await db.Results.AsNoTracking()
        .Include(r => r.Exam)
        .Where(r => r.RollNumber == roll)
        .Select(r => new ExamResultDto(
            r.ExamId,
            r.Exam!.Title,
            r.Exam.CourseCode,
            r.Exam.CourseTitle,
            r.RollNumber,
            r.StudentName,
            r.MarksObtained,
            r.Exam.MaxMarks,
            r.Grade,
            r.GradePoints,
            r.Exam.IsPublished))
        .ToListAsync();
    return Results.Ok(list);
}).RequireAuthorization("AllCampusUsers");

app.MapPost("/api/exams/{examId:int}/publish", async (int examId, PublishMarksRequest req, ExamDbContext db, IIntegrationEventPublisher publisher) =>
{
    var exam = await db.Exams.Include(e => e.Results).FirstOrDefaultAsync(e => e.Id == examId);
    if (exam is null) return Results.NotFound();

    var notifyItems = new List<StudentResultNotificationItem>();
    foreach (var item in req.Marks)
    {
        if (item.MarksObtained < 0 || item.MarksObtained > exam.MaxMarks)
            return Results.BadRequest(new { error = $"Invalid marks for {item.RollNumber}." });

        var pct = exam.MaxMarks <= 0 ? 0 : (item.MarksObtained / exam.MaxMarks) * 100m;
        var (grade, gp) = pct switch
        {
            >= 90m => ("O", 10.0m),
            >= 80m => ("A+", 9.0m),
            >= 70m => ("A", 8.0m),
            >= 60m => ("B+", 7.0m),
            >= 50m => ("B", 6.0m),
            >= 40m => ("C", 5.0m),
            _ => ("F", 0.0m)
        };

        var roll = item.RollNumber.Trim().ToUpperInvariant();
        var existing = exam.Results.FirstOrDefault(r => r.RollNumber == roll);
        if (existing is null)
        {
            db.Results.Add(new ResultRecord
            {
                ExamId = exam.Id,
                RollNumber = roll,
                StudentName = item.StudentName,
                MarksObtained = item.MarksObtained,
                Grade = grade,
                GradePoints = gp
            });
        }
        else
        {
            existing.MarksObtained = item.MarksObtained;
            existing.Grade = grade;
            existing.GradePoints = gp;
        }

        notifyItems.Add(new StudentResultNotificationItem(0, roll, item.StudentName, string.Empty, item.MarksObtained, exam.MaxMarks, grade));
    }

    exam.IsPublished = true;
    await db.SaveChangesAsync();

    // M2: Publish ResultPublishedEvent to Azure Service Bus
    await publisher.PublishAsync("result-published", new ResultPublishedEvent
    {
        ExamId = exam.Id,
        ExamTitle = exam.Title,
        CourseCode = exam.CourseCode,
        CourseTitle = exam.CourseTitle,
        StudentResults = notifyItems
    });

    return Results.Ok(new { message = "Results published and ResultPublishedEvent emitted.", count = notifyItems.Count });
}).RequireAuthorization("FacultyOrAdmin");

app.MapGet("/health", () => Results.Ok(new { service = "ExamService", status = "Healthy" }));

app.Run();

public sealed record MarkSubmissionItem(string RollNumber, string StudentName, decimal MarksObtained);
public sealed record PublishMarksRequest(List<MarkSubmissionItem> Marks);
