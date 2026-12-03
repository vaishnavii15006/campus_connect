using System.Linq.Expressions;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Moq;
using Xunit;

namespace CampusConnect.Tests;

public class StudentAndCourseServiceTests
{
    private readonly Mock<IStudentRepository> _studentRepo = new();
    private readonly Mock<IRepository<Department>> _deptRepo = new();
    private readonly Mock<ICourseRepository> _courseRepo = new();
    private readonly Mock<IRepository<Enrolment>> _enrolRepo = new();

    [Fact]
    public async Task AdmitStudentAsync_ValidModel_PersistsNormalizedStudent()
    {
        _deptRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = 1, Code = "CS", Name = "Computer Science" });
        _studentRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Student, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new StudentService(_studentRepo.Object, _deptRepo.Object);
        var model = new AdmissionFormViewModel
        {
            RollNumber = "cs2026001",
            FullName = "  Kavya Reddy  ",
            Email = "KAVYA@CampusConnect.edu",
            PhoneNumber = "9876500001",
            DateOfBirth = new DateTime(2006, 2, 10),
            AdmissionDate = DateTime.UtcNow.Date,
            DepartmentId = 1,
            CurrentSemester = 1,
            EntranceScore = 88m,
            ScholarshipPercentage = 15m
        };

        var result = await service.AdmitStudentAsync(model);

        Assert.Equal("CS2026001", result.RollNumber);
        Assert.Equal("kavya@campusconnect.edu", result.Email);
        Assert.Equal("Kavya Reddy", result.FullName);
        _studentRepo.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Once);
        _studentRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdmitStudentAsync_MissingDepartment_ThrowsNotFoundException()
    {
        _deptRepo.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((Department?)null);
        var service = new StudentService(_studentRepo.Object, _deptRepo.Object);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AdmitStudentAsync(new AdmissionFormViewModel { DepartmentId = 99 }));
    }

    [Fact]
    public async Task AdmitStudentAsync_DuplicateEmail_ThrowsDomainException()
    {
        _deptRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = 1, Code = "CS" });
        _studentRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Student, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new StudentService(_studentRepo.Object, _deptRepo.Object);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.AdmitStudentAsync(new AdmissionFormViewModel { DepartmentId = 1, Email = "dup@edu.in", RollNumber = "CS2026099" }));
    }

    [Fact]
    public async Task GetGpaAsync_CalculatesCreditWeightedGpa()
    {
        var course4Cr = new Course { Id = 1, Credits = 4 };
        var course3Cr = new Course { Id = 2, Credits = 3 };
        var student = new Student
        {
            Id = 5,
            RollNumber = "CS2024001",
            Results =
            [
                new Result { GradePoints = 10.0m, Exam = new Exam { Course = course4Cr } },
                new Result { GradePoints = 8.0m, Exam = new Exam { Course = course3Cr } }
            ]
        };
        _studentRepo.Setup(r => r.GetDetailedByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(student);

        var service = new StudentService(_studentRepo.Object, _deptRepo.Object);
        var gpa = await service.GetGpaAsync(5);

        // (10*4 + 8*3) / 7 = 64 / 7 = 9.14
        Assert.Equal(9.14m, gpa);
    }

    [Fact]
    public async Task IsEmailAvailableAsync_ReturnsFalseWhenEmailExists()
    {
        _studentRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Student, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new StudentService(_studentRepo.Object, _deptRepo.Object);

        Assert.False(await service.IsEmailAvailableAsync("taken@campusconnect.edu"));
    }

    [Fact]
    public async Task EnrolStudentAsync_ValidRequest_CreatesActiveEnrolment()
    {
        _studentRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Student { Id = 1 });
        _courseRepo.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(new Course { Id = 2 });
        _enrolRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Enrolment, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _enrolRepo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Enrolment, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Enrolment>());

        var service = new CourseService(_courseRepo.Object, _studentRepo.Object, _enrolRepo.Object);
        await service.EnrolStudentAsync(1, 2);

        _enrolRepo.Verify(r => r.AddAsync(It.Is<Enrolment>(e => e.StudentId == 1 && e.CourseId == 2 && e.Status == "Active"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EnrolStudentAsync_ExceedsSixCourses_ThrowsDomainException()
    {
        _studentRepo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Student { Id = 1 });
        _courseRepo.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new Course { Id = 7 });
        _enrolRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Enrolment, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _enrolRepo.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Enrolment, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Range(1, 6).Select(i => new Enrolment { StudentId = 1, CourseId = i, Status = "Active" }).ToList());

        var service = new CourseService(_courseRepo.Object, _studentRepo.Object, _enrolRepo.Object);

        await Assert.ThrowsAsync<DomainException>(() => service.EnrolStudentAsync(1, 7));
    }

    [Fact]
    public async Task CreateCourseAsync_DuplicateCode_ThrowsDomainException()
    {
        _courseRepo.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Course, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new CourseService(_courseRepo.Object, _studentRepo.Object, _enrolRepo.Object);

        await Assert.ThrowsAsync<DomainException>(() => service.CreateCourseAsync(new Course { CourseCode = "CS301" }));
    }
}
