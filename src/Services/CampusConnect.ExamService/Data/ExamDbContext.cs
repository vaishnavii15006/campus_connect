using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.ExamService.Data;

public class ExamDbContext(DbContextOptions<ExamDbContext> options) : DbContext(options)
{
    public DbSet<ExamRecord> Exams => Set<ExamRecord>();
    public DbSet<ResultRecord> Results => Set<ResultRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ResultRecord>().HasIndex(r => new { r.ExamId, r.RollNumber }).IsUnique();
    }
}

public class ExamRecord
{
    public int Id { get; set; }
    [Required, StringLength(120)] public string Title { get; set; } = string.Empty;
    [Required, StringLength(16)] public string CourseCode { get; set; } = string.Empty;
    [Required, StringLength(150)] public string CourseTitle { get; set; } = string.Empty;
    public int Credits { get; set; } = 4;
    public DateTime ExamDate { get; set; } = DateTime.UtcNow.Date;
    [Column(TypeName = "decimal(6,2)")] public decimal MaxMarks { get; set; } = 100m;
    public bool IsPublished { get; set; }
    public ICollection<ResultRecord> Results { get; set; } = new List<ResultRecord>();
}

public class ResultRecord
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public ExamRecord? Exam { get; set; }
    [Required, StringLength(20)] public string RollNumber { get; set; } = string.Empty;
    [Required, StringLength(120)] public string StudentName { get; set; } = string.Empty;
    [Column(TypeName = "decimal(6,2)")] public decimal MarksObtained { get; set; }
    [StringLength(5)] public string Grade { get; set; } = "F";
    [Column(TypeName = "decimal(4,2)")] public decimal GradePoints { get; set; }
}
