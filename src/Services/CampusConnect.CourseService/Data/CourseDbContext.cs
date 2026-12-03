using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.CourseService.Data;

public class CourseDbContext(DbContextOptions<CourseDbContext> options) : DbContext(options)
{
    public DbSet<CourseRecord> Courses => Set<CourseRecord>();
    public DbSet<EnrolmentRecord> Enrolments => Set<EnrolmentRecord>();
    public DbSet<TimetableSlotRecord> TimetableSlots => Set<TimetableSlotRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CourseRecord>().HasIndex(c => c.CourseCode).IsUnique();
        modelBuilder.Entity<EnrolmentRecord>().HasIndex(e => new { e.RollNumber, e.CourseCode }).IsUnique();
    }
}

public class CourseRecord
{
    public int Id { get; set; }
    [Required, StringLength(16)] public string CourseCode { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Title { get; set; } = string.Empty;
    public int Credits { get; set; } = 3;
    [Required, StringLength(10)] public string DepartmentCode { get; set; } = string.Empty;
    public int Semester { get; set; } = 3;
    [Required, StringLength(100)] public string FacultyName { get; set; } = string.Empty;
}

public class EnrolmentRecord
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string RollNumber { get; set; } = string.Empty;
    [Required, StringLength(16)] public string CourseCode { get; set; } = string.Empty;
    public DateTime EnrolmentDate { get; set; } = DateTime.UtcNow.Date;
    [Required, StringLength(20)] public string Status { get; set; } = "Active";
}

public class TimetableSlotRecord
{
    public int Id { get; set; }
    [Required, StringLength(16)] public string CourseCode { get; set; } = string.Empty;
    [Required, StringLength(150)] public string CourseTitle { get; set; } = string.Empty;
    [Required, StringLength(10)] public string DepartmentCode { get; set; } = string.Empty;
    public int Semester { get; set; } = 3;
    [Required, StringLength(20)] public string DayOfWeek { get; set; } = "Monday";
    [Required, StringLength(30)] public string TimeSlot { get; set; } = "09:00 - 10:30";
    [Required, StringLength(30)] public string RoomNumber { get; set; } = "CS-Lab-1";
    [Required, StringLength(100)] public string FacultyName { get; set; } = string.Empty;
}
