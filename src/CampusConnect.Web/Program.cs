using CampusConnect.Shared.Configuration;
using CampusConnect.Shared.Messaging;
using CampusConnect.Shared.Security;
using CampusConnect.Web.Data;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// M3: Azure Key Vault (Managed Identity) & Azure App Configuration + Feature Flags
builder.AddCampusConnectCloudConfiguration();

builder.Services.AddDbContext<CampusConnectDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// M1: Repository Pattern & Service Layer (SOLID DI)
builder.Services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
builder.Services.AddScoped<IExamRepository, ExamRepository>();

builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IExamService, ExamService>();
builder.Services.AddScoped<ICsvService, CsvService>();
builder.Services.AddScoped<IRagAdvisorService, RagAdvisorService>();
builder.Services.AddSingleton<IIntegrationEventPublisher, AzureServiceBusPublisher>();

// M1: Custom Route Constraint
builder.Services.Configure<RouteOptions>(options =>
{
    options.ConstraintMap.Add("rollno", typeof(RollNumberRouteConstraint));
});

// M1: Session & Cookies
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".CampusConnect.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// M1: MVC + Custom Filters
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<AuditLogActionFilter>();
    options.Filters.Add<CampusExceptionFilter>();
});

var app = builder.Build();

// Apply EF Core migrations & seed SQL Server on startup when reachable
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<CampusConnectDbContext>();
        await db.Database.MigrateAsync();
        await DbInitializer.SeedAsync(db);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Database migration/seed skipped at startup. Ensure SQL Server is running and run 'dotnet ef database update'.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseCampusConnectSecurityHeaders();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "studentRollRoute",
    pattern: "students/roll/{rollNumber:rollno}",
    defaults: new { controller = "Students", action = "ByRoll" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
