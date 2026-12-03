using System.Text.Json;
using CampusConnect.CourseService.Data;
using CampusConnect.Shared.Configuration;
using CampusConnect.Shared.Contracts;
using CampusConnect.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

var builder = WebApplication.CreateBuilder(args);
builder.AddCampusConnectCloudConfiguration();

builder.Services.AddDbContext<CourseDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("CourseDb")));

var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "CampusConnect:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddCampusConnectJwtAuth(builder.Configuration);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<CourseDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (!await db.Courses.AnyAsync())
        {
            db.Courses.AddRange(
                new CourseRecord { CourseCode = "CS301", Title = "Data Structures & Algorithms", Credits = 4, DepartmentCode = "CS", Semester = 3, FacultyName = "Prof. Kavita Menon" },
                new CourseRecord { CourseCode = "CS302", Title = "Database Management Systems", Credits = 4, DepartmentCode = "CS", Semester = 3, FacultyName = "Prof. Rajesh Kulkarni" },
                new CourseRecord { CourseCode = "EC301", Title = "Digital Signal Processing", Credits = 4, DepartmentCode = "EC", Semester = 3, FacultyName = "Dr. Vikram Iyer" }
            );
            db.TimetableSlots.AddRange(
                new TimetableSlotRecord { CourseCode = "CS301", CourseTitle = "Data Structures & Algorithms", DepartmentCode = "CS", Semester = 3, DayOfWeek = "Monday", TimeSlot = "09:00 - 10:30", RoomNumber = "LH-201", FacultyName = "Prof. Kavita Menon" },
                new TimetableSlotRecord { CourseCode = "CS302", CourseTitle = "Database Management Systems", DepartmentCode = "CS", Semester = 3, DayOfWeek = "Tuesday", TimeSlot = "10:30 - 12:00", RoomNumber = "DB-Lab-2", FacultyName = "Prof. Rajesh Kulkarni" },
                new TimetableSlotRecord { CourseCode = "EC301", CourseTitle = "Digital Signal Processing", DepartmentCode = "EC", Semester = 3, DayOfWeek = "Wednesday", TimeSlot = "11:00 - 12:30", RoomNumber = "EC-304", FacultyName = "Dr. Vikram Iyer" }
            );
            db.Enrolments.AddRange(
                new EnrolmentRecord { RollNumber = "CS2024001", CourseCode = "CS301", Status = "Active" },
                new EnrolmentRecord { RollNumber = "CS2024001", CourseCode = "CS302", Status = "Active" },
                new EnrolmentRecord { RollNumber = "CS2024002", CourseCode = "CS301", Status = "Active" },
                new EnrolmentRecord { RollNumber = "EC2024001", CourseCode = "EC301", Status = "Active" }
            );
            await db.SaveChangesAsync();
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "CourseService DB initialization skipped (SQL Server unreachable).");
    }
}

app.UseCampusConnectSecurityHeaders();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/courses", async (CourseDbContext db) =>
{
    var list = await db.Courses.AsNoTracking()
        .OrderBy(c => c.CourseCode)
        .Select(c => new CourseDto(c.Id, c.CourseCode, c.Title, c.Credits, c.DepartmentCode, c.Semester, c.FacultyName))
        .ToListAsync();
    return Results.Ok(list);
}).RequireAuthorization("AllCampusUsers");

app.MapPost("/api/enrolments", async (EnrolRequest req, CourseDbContext db) =>
{
    var roll = req.RollNumber.Trim().ToUpperInvariant();
    var code = req.CourseCode.Trim().ToUpperInvariant();

    if (await db.Enrolments.AnyAsync(e => e.RollNumber == roll && e.CourseCode == code))
        return Results.Conflict(new { error = "Already enrolled." });

    var enrolment = new EnrolmentRecord { RollNumber = roll, CourseCode = code, Status = "Active" };
    db.Enrolments.Add(enrolment);
    await db.SaveChangesAsync();
    return Results.Created($"/api/enrolments/{enrolment.Id}", enrolment);
}).RequireAuthorization("FacultyOrAdmin");

/// <summary>
/// M2 Redis Cache: Caches frequently-read college timetables with 10-minute expiration.
/// </summary>
app.MapGet("/api/timetables", async (string? departmentCode, CourseDbContext db, IDistributedCache cache, HttpContext http) =>
{
    var dept = string.IsNullOrWhiteSpace(departmentCode) ? "ALL" : departmentCode.Trim().ToUpperInvariant();
    var cacheKey = $"timetables:{dept}";

    var cachedJson = await cache.GetStringAsync(cacheKey);
    if (!string.IsNullOrEmpty(cachedJson))
    {
        http.Response.Headers["X-Cache"] = "HIT-REDIS";
        var cached = JsonSerializer.Deserialize<List<TimetableSlotDto>>(cachedJson);
        return Results.Ok(cached);
    }

    var query = db.TimetableSlots.AsNoTracking().AsQueryable();
    if (dept != "ALL")
        query = query.Where(t => t.DepartmentCode == dept);

    var slots = await query.OrderBy(t => t.DayOfWeek).ThenBy(t => t.TimeSlot)
        .Select(t => new TimetableSlotDto(t.Id, t.CourseCode, t.CourseTitle, t.DepartmentCode, t.Semester, t.DayOfWeek, t.TimeSlot, t.RoomNumber, t.FacultyName))
        .ToListAsync();

    await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(slots), new DistributedCacheEntryOptions
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
        SlidingExpiration = TimeSpan.FromMinutes(3)
    });

    http.Response.Headers["X-Cache"] = "MISS-DB";
    return Results.Ok(slots);
}).RequireAuthorization("AllCampusUsers");

app.MapPost("/api/timetables", async (TimetableSlotRecord slot, CourseDbContext db, IDistributedCache cache) =>
{
    slot.CourseCode = slot.CourseCode.Trim().ToUpperInvariant();
    slot.DepartmentCode = slot.DepartmentCode.Trim().ToUpperInvariant();
    db.TimetableSlots.Add(slot);
    await db.SaveChangesAsync();

    await cache.RemoveAsync("timetables:ALL");
    await cache.RemoveAsync($"timetables:{slot.DepartmentCode}");
    return Results.Created($"/api/timetables/{slot.Id}", slot);
}).RequireAuthorization("AdminOnly");

app.MapGet("/health", () => Results.Ok(new { service = "CourseService", status = "Healthy" }));

app.Run();

public sealed record EnrolRequest(string RollNumber, string CourseCode);
