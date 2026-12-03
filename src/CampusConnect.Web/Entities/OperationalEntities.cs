using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampusConnect.Web.Entities;

public class Attendance
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [DataType(DataType.Date)]
    public DateTime AttendanceDate { get; set; } = DateTime.UtcNow.Date;

    public bool IsPresent { get; set; }

    [StringLength(200)]
    public string? Remarks { get; set; }
}

public class Exam
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime ExamDate { get; set; } = DateTime.UtcNow.Date;

    [Range(10, 200)]
    [Column(TypeName = "decimal(6,2)")]
    public decimal MaxMarks { get; set; } = 100;

    public bool IsPublished { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public ICollection<Result> Results { get; set; } = new List<Result>();
}

public class Result
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Column(TypeName = "decimal(6,2)")]
    public decimal MarksObtained { get; set; }

    [StringLength(5)]
    public string Grade { get; set; } = "F";

    [Column(TypeName = "decimal(4,2)")]
    public decimal GradePoints { get; set; }

    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}

public class FeePayment
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    [Required, StringLength(40)]
    public string PaymentReference { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string SemesterLabel { get; set; } = "Fall 2026";

    public DateTime PaidAtUtc { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string ActionName { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string EntityName { get; set; } = string.Empty;

    [StringLength(500)]
    public string Details { get; set; } = string.Empty;

    [StringLength(80)]
    public string PerformedBy { get; set; } = "System";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class StudentNotification
{
    public int Id { get; set; }
    public int StudentId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
