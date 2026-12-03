using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.ViewModels;

namespace CampusConnect.Web.Services;

public interface IStudentService
{
    Task<IReadOnlyList<StudentListItemViewModel>> SearchStudentsAsync(string? query, int? departmentId, CancellationToken ct = default);
    Task<Student?> GetStudentDetailsAsync(int id, CancellationToken ct = default);
    Task<Student?> GetStudentByRollAsync(string rollNumber, CancellationToken ct = default);
    Task<Student> AdmitStudentAsync(AdmissionFormViewModel model, CancellationToken ct = default);
    Task<bool> IsEmailAvailableAsync(string email, CancellationToken ct = default);
    Task<bool> IsRollNumberAvailableAsync(string rollNumber, CancellationToken ct = default);
    Task<decimal> GetGpaAsync(int studentId, CancellationToken ct = default);
}

public class StudentService(
    IStudentRepository studentRepository,
    IRepository<Department> departmentRepository) : IStudentService
{
    public async Task<IReadOnlyList<StudentListItemViewModel>> SearchStudentsAsync(string? query, int? departmentId, CancellationToken ct = default)
    {
        var students = await studentRepository.SearchWithDepartmentAsync(query, departmentId, ct);
        return students.Select(s => new StudentListItemViewModel
        {
            Id = s.Id,
            RollNumber = s.RollNumber,
            FullName = s.FullName,
            Email = s.Email,
            DepartmentCode = s.Department?.Code ?? "-",
            DepartmentName = s.Department?.Name ?? "-",
            Semester = s.CurrentSemester,
            Gpa = AcademicGrading.ComputeWeightedGpa(s.Results),
            FeeCleared = s.FeeCleared
        }).ToList();
    }

    public Task<Student?> GetStudentDetailsAsync(int id, CancellationToken ct = default) =>
        studentRepository.GetDetailedByIdAsync(id, ct);

    public Task<Student?> GetStudentByRollAsync(string rollNumber, CancellationToken ct = default) =>
        studentRepository.GetByRollNumberAsync(rollNumber, ct);

    public async Task<Student> AdmitStudentAsync(AdmissionFormViewModel model, CancellationToken ct = default)
    {
        var dept = await departmentRepository.GetByIdAsync(model.DepartmentId, ct)
            ?? throw new NotFoundException(nameof(Department), model.DepartmentId);

        if (await studentRepository.AnyAsync(s => s.Email == model.Email, ct))
            throw new DomainException($"Email '{model.Email}' is already registered.");

        if (await studentRepository.AnyAsync(s => s.RollNumber == model.RollNumber, ct))
            throw new DomainException($"Roll Number '{model.RollNumber}' is already assigned.");

        var student = new Student
        {
            RollNumber = model.RollNumber.Trim().ToUpperInvariant(),
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim().ToLowerInvariant(),
            PhoneNumber = model.PhoneNumber.Trim(),
            DateOfBirth = model.DateOfBirth.Date,
            AdmissionDate = model.AdmissionDate.Date,
            CurrentSemester = model.CurrentSemester,
            EntranceScore = model.EntranceScore,
            ScholarshipPercentage = model.ScholarshipPercentage,
            FeeCleared = true,
            DepartmentId = dept.Id
        };

        await studentRepository.AddAsync(student, ct);
        await studentRepository.SaveChangesAsync(ct);
        return student;
    }

    public async Task<bool> IsEmailAvailableAsync(string email, CancellationToken ct = default) =>
        !await studentRepository.AnyAsync(s => s.Email == email.Trim().ToLowerInvariant(), ct);

    public async Task<bool> IsRollNumberAvailableAsync(string rollNumber, CancellationToken ct = default) =>
        !await studentRepository.AnyAsync(s => s.RollNumber == rollNumber.Trim().ToUpperInvariant(), ct);

    public async Task<decimal> GetGpaAsync(int studentId, CancellationToken ct = default)
    {
        var student = await studentRepository.GetDetailedByIdAsync(studentId, ct)
            ?? throw new NotFoundException(nameof(Student), studentId);
        return AcademicGrading.ComputeWeightedGpa(student.Results);
    }
}

public interface ICourseService
{
    Task<IReadOnlyList<Course>> GetAllCoursesAsync(CancellationToken ct = default);
    Task<Course?> GetCourseDetailsAsync(int id, CancellationToken ct = default);
    Task<Course> CreateCourseAsync(Course course, CancellationToken ct = default);
    Task EnrolStudentAsync(int studentId, int courseId, CancellationToken ct = default);
    Task DropEnrolmentAsync(int studentId, int courseId, CancellationToken ct = default);
}

public class CourseService(
    ICourseRepository courseRepository,
    IStudentRepository studentRepository,
    IRepository<Enrolment> enrolmentRepository) : ICourseService
{
    public Task<IReadOnlyList<Course>> GetAllCoursesAsync(CancellationToken ct = default) =>
        courseRepository.GetAllWithDepartmentAndEnrolmentsAsync(ct);

    public Task<Course?> GetCourseDetailsAsync(int id, CancellationToken ct = default) =>
        courseRepository.GetDetailedByIdAsync(id, ct);

    public async Task<Course> CreateCourseAsync(Course course, CancellationToken ct = default)
    {
        course.CourseCode = course.CourseCode.Trim().ToUpperInvariant();
        if (await courseRepository.AnyAsync(c => c.CourseCode == course.CourseCode, ct))
            throw new DomainException($"Course code '{course.CourseCode}' already exists.");

        await courseRepository.AddAsync(course, ct);
        await courseRepository.SaveChangesAsync(ct);
        return course;
    }

    public async Task EnrolStudentAsync(int studentId, int courseId, CancellationToken ct = default)
    {
        _ = await studentRepository.GetByIdAsync(studentId, ct)
            ?? throw new NotFoundException(nameof(Student), studentId);
        _ = await courseRepository.GetByIdAsync(courseId, ct)
            ?? throw new NotFoundException(nameof(Course), courseId);

        if (await enrolmentRepository.AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId, ct))
            throw new DomainException("Student is already enrolled in this course.");

        var activeCount = (await enrolmentRepository.FindAsync(e => e.StudentId == studentId && e.Status == "Active", ct)).Count;
        if (activeCount >= 6)
            throw new DomainException("Maximum semester load of 6 courses reached (per Student Handbook).");

        await enrolmentRepository.AddAsync(new Enrolment
        {
            StudentId = studentId,
            CourseId = courseId,
            EnrolmentDate = DateTime.UtcNow.Date,
            Status = "Active"
        }, ct);

        await enrolmentRepository.SaveChangesAsync(ct);
    }

    public async Task DropEnrolmentAsync(int studentId, int courseId, CancellationToken ct = default)
    {
        var matches = await enrolmentRepository.FindAsync(e => e.StudentId == studentId && e.CourseId == courseId, ct);
        var enrolment = matches.FirstOrDefault()
            ?? throw new NotFoundException(nameof(Enrolment), $"{studentId}-{courseId}");

        enrolmentRepository.Remove(enrolment);
        await enrolmentRepository.SaveChangesAsync(ct);
    }
}
