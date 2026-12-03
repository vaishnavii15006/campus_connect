using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.StudentService.Data;

public class StudentDbContext(DbContextOptions<StudentDbContext> options) : DbContext(options)
{
    public DbSet<StudentRecord> Students => Set<StudentRecord>();
    public DbSet<AttendanceRecord> Attendances => Set<AttendanceRecord>();
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StudentRecord>().HasIndex(s => s.RollNumber).IsUnique();
        modelBuilder.Entity<StudentRecord>().HasIndex(s => s.Email).IsUnique();
        modelBuilder.Entity<AttendanceRecord>().HasIndex(a => new { a.RollNumber, a.CourseCode, a.AttendanceDate });
    }
}

public class StudentRecord
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string RollNumber { get; set; } = string.Empty;
    [Required, StringLength(120)] public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required, StringLength(10)] public string DepartmentCode { get; set; } = string.Empty;
    [Required, StringLength(100)] public string DepartmentName { get; set; } = string.Empty;
    public int Semester { get; set; } = 3;
    public decimal Gpa { get; set; }
    public bool FeeCleared { get; set; } = true;
}

public class AttendanceRecord
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string RollNumber { get; set; } = string.Empty;
    [Required, StringLength(16)] public string CourseCode { get; set; } = string.Empty;
    [Required, StringLength(120)] public string CourseTitle { get; set; } = string.Empty;
    public DateTime AttendanceDate { get; set; } = DateTime.UtcNow.Date;
    public bool IsPresent { get; set; }
}

public class NotificationRecord
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string RollNumber { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Title { get; set; } = string.Empty;
    [Required, StringLength(500)] public string Message { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
