using System.ComponentModel.DataAnnotations;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CampusConnect.Web.ViewModels;

public sealed class AdmissionFormViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Roll Number is required.")]
    [RegularExpression(@"^[A-Z]{2,4}\d{4,}$", ErrorMessage = "Format must be 2-4 uppercase letters followed by 4+ digits (e.g. CS2026001).")]
    [Remote(action: "IsRollNumberAvailable", controller: "Admissions", ErrorMessage = "This Roll Number is already assigned.")]
    [Display(Name = "Roll Number")]
    public string RollNumber { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 3)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    [Remote(action: "IsEmailAvailable", controller: "Admissions", ErrorMessage = "An applicant or student with this email already exists.")]
    [Display(Name = "College / Personal Email")]
    public string Email { get; set; } = string.Empty;

    [Required, Phone]
    [Display(Name = "Phone Number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    [MinimumAge(16, ErrorMessage = "Applicant must be at least 16 years old on admission.")]
    [Display(Name = "Date of Birth")]
    public DateTime DateOfBirth { get; set; } = new DateTime(2007, 1, 15);

    [Required, DataType(DataType.Date)]
    [Display(Name = "Admission Date")]
    public DateTime AdmissionDate { get; set; } = DateTime.UtcNow.Date;

    [Required]
    [Display(Name = "Department")]
    public int DepartmentId { get; set; }

    [Range(1, 8)]
    [Display(Name = "Starting Semester")]
    public int CurrentSemester { get; set; } = 1;

    [Range(0, 100)]
    [Display(Name = "Entrance Exam Score (%)")]
    public decimal EntranceScore { get; set; } = 80;

    [Range(0, 100)]
    [Display(Name = "Requested Scholarship (%)")]
    public decimal ScholarshipPercentage { get; set; }

    public IEnumerable<SelectListItem> Departments { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AdmissionDate.Date > DateTime.UtcNow.Date.AddDays(30))
        {
            yield return new ValidationResult(
                "Admission date cannot be more than 30 days in the future.",
                [nameof(AdmissionDate)]);
        }

        if (ScholarshipPercentage > 0 && EntranceScore < 75m)
        {
            yield return new ValidationResult(
                "Merit scholarship requires an Entrance Exam Score of at least 75%.",
                [nameof(ScholarshipPercentage), nameof(EntranceScore)]);
        }
    }
}

public sealed class StudentListItemViewModel
{
    public int Id { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int Semester { get; set; }
    public decimal Gpa { get; set; }
    public bool FeeCleared { get; set; }
}

public sealed class AttendanceShortageItemViewModel
{
    public int StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public int AttendedClasses { get; set; }
    public int TotalClasses { get; set; }
    public double Percentage { get; set; }
    public string StatusLabel => Percentage >= 75 ? "Eligible" : Percentage >= 65 ? "Condonation Window" : "Shortage / Debarred";
}

public sealed class AttendanceMarkViewModel
{
    [Required]
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    public DateTime AttendanceDate { get; set; } = DateTime.UtcNow.Date;

    public List<StudentAttendanceRow> Students { get; set; } = [];
    public IEnumerable<SelectListItem> Courses { get; set; } = [];
}

public sealed class StudentAttendanceRow
{
    public int StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool IsPresent { get; set; } = true;
    public string? Remarks { get; set; }
}

public sealed class MarksEntryViewModel : IValidatableObject
{
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public decimal MaxMarks { get; set; }
    public bool PublishImmediately { get; set; } = true;
    public List<StudentMarksRow> Rows { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var row in Rows)
        {
            if (row.MarksObtained < 0 || row.MarksObtained > MaxMarks)
            {
                yield return new ValidationResult(
                    $"Marks for {row.RollNumber} must be between 0 and {MaxMarks}.",
                    [nameof(Rows)]);
            }
        }
    }
}

public sealed class StudentMarksRow
{
    public int StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    [Range(0, 200)]
    public decimal MarksObtained { get; set; }
}

public sealed class EnrolmentManageViewModel
{
    [Required]
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public int SelectedStudentId { get; set; }
    public List<Student> EnrolledStudents { get; set; } = [];
    public IEnumerable<SelectListItem> AvailableStudents { get; set; } = [];
}

public sealed class DashboardViewModel
{
    public int TotalStudents { get; set; }
    public int TotalCourses { get; set; }
    public int TotalDepartments { get; set; }
    public int ShortageCount { get; set; }
    public bool OnlineFeePaymentEnabled { get; set; }
    public string AcademicTerm { get; set; } = "Fall 2026";
    public IReadOnlyList<StudentListItemViewModel> TopStudents { get; set; } = [];
    public IReadOnlyList<AttendanceShortageItemViewModel> RecentShortages { get; set; } = [];
    public IReadOnlyList<StudentNotification> RecentNotifications { get; set; } = [];
}

public sealed class FeePaymentViewModel
{
    [Required]
    public int StudentId { get; set; }

    [Required, Range(100, 500000)]
    public decimal Amount { get; set; } = 45000m;

    [Required, StringLength(30)]
    public string SemesterLabel { get; set; } = "Fall 2026";

    public IEnumerable<SelectListItem> Students { get; set; } = [];
    public IReadOnlyList<FeePayment> RecentPayments { get; set; } = [];
}
