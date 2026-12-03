using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampusConnect.Web.Entities;

public class Department
{
    public int Id { get; set; }

    [Required, StringLength(10)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    public string HeadOfDepartment { get; set; } = string.Empty;

    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
}

public class Student
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string RollNumber { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Phone, StringLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    public DateTime DateOfBirth { get; set; }
    public DateTime AdmissionDate { get; set; } = DateTime.UtcNow.Date;

    [Range(1, 8)]
    public int CurrentSemester { get; set; } = 1;

    [Column(TypeName = "decimal(5,2)")]
    public decimal EntranceScore { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal ScholarshipPercentage { get; set; }

    public bool FeeCleared { get; set; } = true;

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public ICollection<Enrolment> Enrolments { get; set; } = new List<Enrolment>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
    public ICollection<Result> Results { get; set; } = new List<Result>();
    public ICollection<FeePayment> FeePayments { get; set; } = new List<FeePayment>();
}

public class Course
{
    public int Id { get; set; }

    [Required, StringLength(16)]
    public string CourseCode { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Range(1, 6)]
    public int Credits { get; set; } = 3;

    [Range(1, 8)]
    public int Semester { get; set; } = 1;

    [Required, StringLength(100)]
    public string FacultyName { get; set; } = string.Empty;

    [StringLength(60)]
    public string ScheduleSlot { get; set; } = "Mon/Wed 09:00-10:30";

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public ICollection<Enrolment> Enrolments { get; set; } = new List<Enrolment>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
    public ICollection<Exam> Exams { get; set; } = new List<Exam>();
}

/// <summary>
/// Explicit many-to-many join entity between Student and Course.
/// </summary>
public class Enrolment
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public DateTime EnrolmentDate { get; set; } = DateTime.UtcNow.Date;

    [Required, StringLength(20)]
    public string Status { get; set; } = "Active";
}
