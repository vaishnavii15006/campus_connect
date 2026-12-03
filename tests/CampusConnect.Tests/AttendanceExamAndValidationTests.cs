using System.ComponentModel.DataAnnotations;
using System.Text;
using CampusConnect.Shared;
using CampusConnect.Shared.Events;
using CampusConnect.Shared.Messaging;
using CampusConnect.Web.Entities;
using CampusConnect.Web.Infrastructure;
using CampusConnect.Web.Repositories;
using CampusConnect.Web.Services;
using CampusConnect.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using Xunit;

namespace CampusConnect.Tests;

public class AttendanceExamAndValidationTests
{
    [Fact]
    public async Task GetAttendanceReportAsync_FiltersOnlyStudentsBelowThreshold()
    {
        var attRepo = new Mock<IAttendanceRepository>();
        var courseRepo = new Mock<ICourseRepository>();
        var studentRepo = new Mock<IStudentRepository>();

        var dept = new Department { Id = 1, Code = "CS" };
        var s1 = new Student { Id = 1, RollNumber = "CS2024001", FullName = "Aarav", DepartmentId = 1, Department = dept };
        var s2 = new Student { Id = 2, RollNumber = "CS2024002", FullName = "Priya", DepartmentId = 1, Department = dept };
        var c1 = new Course { Id = 10, CourseCode = "CS301", Title = "DSA" };

        var records = new List<Attendance>
        {
            // Aarav: 4/4 = 100%
            new() { StudentId = 1, Student = s1, CourseId = 10, Course = c1, IsPresent = true },
            new() { StudentId = 1, Student = s1, CourseId = 10, Course = c1, IsPresent = true },
            // Priya: 1/4 = 25% (Shortage)
            new() { StudentId = 2, Student = s2, CourseId = 10, Course = c1, IsPresent = true },
            new() { StudentId = 2, Student = s2, CourseId = 10, Course = c1, IsPresent = false },
            new() { StudentId = 2, Student = s2, CourseId = 10, Course = c1, IsPresent = false },
            new() { StudentId = 2, Student = s2, CourseId = 10, Course = c1, IsPresent = false }
        };

        attRepo.Setup(r => r.GetAllWithDetailsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(records);

        var service = new AttendanceService(attRepo.Object, courseRepo.Object, studentRepo.Object);
        var shortages = await service.GetAttendanceReportAsync(null, 75.0);

        Assert.Single(shortages);
        Assert.Equal("CS2024002", shortages[0].RollNumber);
        Assert.Equal(25.0, shortages[0].Percentage);
    }

    [Fact]
    public async Task GetStudentAttendanceSummaryAsync_WhenAttendance80AndFeeCleared_IsEligible()
    {
        var attRepo = new Mock<IAttendanceRepository>();
        var courseRepo = new Mock<ICourseRepository>();
        var studentRepo = new Mock<IStudentRepository>();

        var course = new Course { Id = 1, CourseCode = "CS301", Title = "DSA" };
        var student = new Student
        {
            Id = 1,
            RollNumber = "CS2024001",
            FullName = "Aarav",
            FeeCleared = true,
            Department = new Department { Code = "CS" },
            Attendances = Enumerable.Range(0, 10)
                .Select(i => new Attendance { CourseId = 1, Course = course, IsPresent = i < 8 })
                .ToList()
        };
        studentRepo.Setup(r => r.GetByRollNumberAsync("CS2024001", It.IsAny<CancellationToken>())).ReturnsAsync(student);

        var service = new AttendanceService(attRepo.Object, courseRepo.Object, studentRepo.Object);
        var summary = await service.GetStudentAttendanceSummaryAsync("CS2024001");

        Assert.NotNull(summary);
        Assert.True(summary!.IsEligibleForExams);
        Assert.Equal(80.0, summary.OverallPercentage);
    }

    [Fact]
    public async Task GetStudentAttendanceSummaryAsync_WhenFeePending_IsNotEligible()
    {
        var attRepo = new Mock<IAttendanceRepository>();
        var courseRepo = new Mock<ICourseRepository>();
        var studentRepo = new Mock<IStudentRepository>();

        var course = new Course { Id = 1, CourseCode = "EC301", Title = "DSP" };
        var student = new Student
        {
            Id = 3,
            RollNumber = "EC2024001",
            FullName = "Rohan",
            FeeCleared = false,
            Department = new Department { Code = "EC" },
            Attendances = Enumerable.Range(0, 10)
                .Select(_ => new Attendance { CourseId = 1, Course = course, IsPresent = true })
                .ToList()
        };
        studentRepo.Setup(r => r.GetByRollNumberAsync("EC2024001", It.IsAny<CancellationToken>())).ReturnsAsync(student);

        var service = new AttendanceService(attRepo.Object, courseRepo.Object, studentRepo.Object);
        var summary = await service.GetStudentAttendanceSummaryAsync("EC2024001");

        Assert.NotNull(summary);
        Assert.False(summary!.IsEligibleForExams);
        Assert.Contains("Pending semester fee clearance", summary.EligibilityReason);
    }

    [Fact]
    public async Task SaveMarksAndPublishAsync_RaisesResultPublishedDomainAndIntegrationEvents()
    {
        var examRepo = new Mock<IExamRepository>();
        var resultRepo = new Mock<IRepository<Result>>();
        var notifRepo = new Mock<IRepository<StudentNotification>>();
        var publisher = new Mock<IIntegrationEventPublisher>();

        var exam = new Exam
        {
            Id = 12,
            Title = "End-Sem",
            MaxMarks = 100,
            Course = new Course { CourseCode = "CS301", Title = "DSA" },
            Results = new List<Result>()
        };
        examRepo.Setup(r => r.GetDetailedByIdAsync(12, It.IsAny<CancellationToken>())).ReturnsAsync(exam);

        var service = new ExamService(examRepo.Object, resultRepo.Object, notifRepo.Object, publisher.Object);
        bool domainEventFired = false;
        service.ResultPublished += (_, args) =>
        {
            domainEventFired = true;
            Assert.Equal("O", args.Results[0].Grade);
        };

        await service.SaveMarksAndPublishAsync(new MarksEntryViewModel
        {
            ExamId = 12,
            PublishImmediately = true,
            Rows = [new StudentMarksRow { StudentId = 1, RollNumber = "CS2024001", FullName = "Aarav", MarksObtained = 95 }]
        });

        Assert.True(domainEventFired);
        publisher.Verify(p => p.PublishAsync("result-published", It.IsAny<ResultPublishedEvent>(), It.IsAny<CancellationToken>()), Times.Once);
        notifRepo.Verify(n => n.AddAsync(It.IsAny<StudentNotification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveMarksAndPublishAsync_MarksAboveMax_ThrowsDomainException()
    {
        var examRepo = new Mock<IExamRepository>();
        var exam = new Exam { Id = 12, MaxMarks = 100, Results = new List<Result>() };
        examRepo.Setup(r => r.GetDetailedByIdAsync(12, It.IsAny<CancellationToken>())).ReturnsAsync(exam);

        var service = new ExamService(
            examRepo.Object,
            Mock.Of<IRepository<Result>>(),
            Mock.Of<IRepository<StudentNotification>>(),
            Mock.Of<IIntegrationEventPublisher>());

        await Assert.ThrowsAsync<DomainException>(() => service.SaveMarksAndPublishAsync(new MarksEntryViewModel
        {
            ExamId = 12,
            Rows = [new StudentMarksRow { StudentId = 1, RollNumber = "CS2024001", MarksObtained = 120 }]
        }));
    }

    [Theory]
    [InlineData(95, 100, "O", 10.0)]
    [InlineData(82, 100, "A+", 9.0)]
    [InlineData(71, 100, "A", 8.0)]
    [InlineData(35, 100, "F", 0.0)]
    public void AcademicGrading_ComputeGrade_MapsExpectedScale(decimal marks, decimal max, string expectedGrade, double expectedGp)
    {
        var (grade, gp) = AcademicGrading.ComputeGrade(marks, max);
        Assert.Equal(expectedGrade, grade);
        Assert.Equal((decimal)expectedGp, gp);
    }

    [Fact]
    public void CsvService_ExportAttendanceShortageCsv_WritesValidCsvHeaderAndRows()
    {
        var csv = new CsvService();
        var bytes = csv.ExportAttendanceShortageCsv(
        [
            new AttendanceShortageItemViewModel
            {
                RollNumber = "CS2024002",
                StudentName = "Priya Patel",
                DepartmentCode = "CS",
                CourseCode = "CS301",
                CourseTitle = "Data Structures",
                AttendedClasses = 6,
                TotalClasses = 10,
                Percentage = 60.0
            }
        ]);

        var content = Encoding.UTF8.GetString(bytes);
        Assert.Contains("RollNumber,StudentName,Department", content);
        Assert.Contains("CS2024002,Priya Patel,CS,CS301", content);
    }

    [Fact]
    public async Task CsvService_ParseAdmissionsCsvAsync_ParsesStudentRows()
    {
        var csv = new CsvService();
        var payload = "RollNumber,FullName,Email,Phone,DOB,Semester,Score\nCS2026101,Neha Gupta,neha@campusconnect.edu,9988776655,2006-03-11,1,89\n";
        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var parsed = await csv.ParseAdmissionsCsvAsync(ms, defaultDepartmentId: 2);

        Assert.Single(parsed);
        Assert.Equal("CS2026101", parsed[0].RollNumber);
        Assert.Equal(2, parsed[0].DepartmentId);
        Assert.Equal(89m, parsed[0].EntranceScore);
    }

    [Fact]
    public void AdmissionFormViewModel_ScholarshipWithout75Score_FailsIValidatableObject()
    {
        var model = new AdmissionFormViewModel
        {
            RollNumber = "CS2026005",
            FullName = "Test Student",
            Email = "test@campusconnect.edu",
            PhoneNumber = "9876543210",
            DateOfBirth = new DateTime(2006, 1, 1),
            AdmissionDate = DateTime.UtcNow.Date,
            DepartmentId = 1,
            EntranceScore = 60m,
            ScholarshipPercentage = 20m
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(results, r => r.ErrorMessage!.Contains("Entrance Exam Score of at least 75%"));
    }

    [Fact]
    public void MinimumAgeAttribute_Under16_FailsValidation()
    {
        var attr = new MinimumAgeAttribute(16);
        var tooYoung = DateTime.UtcNow.Date.AddYears(-14);
        Assert.False(attr.IsValid(tooYoung));
        Assert.True(attr.IsValid(DateTime.UtcNow.Date.AddYears(-19)));
    }

    [Theory]
    [InlineData("CS2024001", true)]
    [InlineData("EC202610", true)]
    [InlineData("invalid", false)]
    [InlineData("12345", false)]
    public void RollNumberRouteConstraint_MatchesExpectedPattern(string input, bool expected)
    {
        var constraint = new RollNumberRouteConstraint();
        var values = new RouteValueDictionary { ["rollNumber"] = input };
        var matched = constraint.Match(null, null, "rollNumber", values, RouteDirection.IncomingRequest);
        Assert.Equal(expected, matched);
    }

    [Fact]
    public void RequireRoleAttribute_BlocksStudentFromAdminEndpoint_AndAllowsAdmin()
    {
        var filter = new RequireRoleAttribute(AppRoles.Admin);

        var studentHttp = new DefaultHttpContext();
        studentHttp.Request.Headers["Cookie"] = "cc_last_role=Student";
        var studentSession = new TestSession();
        studentSession.Set("UserRole", Encoding.UTF8.GetBytes(AppRoles.Student));
        studentHttp.Session = studentSession;

        var studentCtx = new ActionExecutingContext(
            new ActionContext(studentHttp, new RouteData(), new ActionDescriptor()),
            [],
            new Dictionary<string, object?>(),
            new object());

        Assert.Throws<DomainException>(() => filter.OnActionExecuting(studentCtx));

        var adminHttp = new DefaultHttpContext();
        var adminSession = new TestSession();
        adminSession.Set("UserRole", Encoding.UTF8.GetBytes(AppRoles.Admin));
        adminHttp.Session = adminSession;

        var adminCtx = new ActionExecutingContext(
            new ActionContext(adminHttp, new RouteData(), new ActionDescriptor()),
            [],
            new Dictionary<string, object?>(),
            new object());

        filter.OnActionExecuting(adminCtx);
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = [];
        public string Id => "test-session";
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _store.Keys;
        public void Clear() => _store.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _store.Remove(key);
        public void Set(string key, byte[] value) => _store[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
    }
}
