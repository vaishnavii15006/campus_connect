using CampusConnect.Web.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Web.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(CampusConnectDbContext context)
    {
        if (await context.Departments.AnyAsync())
            return;

        var csDept = new Department { Code = "CS", Name = "Computer Science & Engineering", HeadOfDepartment = "Dr. Ananya Rao" };
        var ecDept = new Department { Code = "EC", Name = "Electronics & Communication", HeadOfDepartment = "Dr. Vikram Iyer" };
        var meDept = new Department { Code = "ME", Name = "Mechanical Engineering", HeadOfDepartment = "Dr. Suresh Nair" };

        context.Departments.AddRange(csDept, ecDept, meDept);
        await context.SaveChangesAsync();

        var students = new List<Student>
        {
            new()
            {
                RollNumber = "CS2024001", FullName = "Aarav Sharma", Email = "aarav.sharma@campusconnect.edu",
                PhoneNumber = "9876543210", DateOfBirth = new DateTime(2005, 4, 12), AdmissionDate = new DateTime(2024, 8, 1),
                CurrentSemester = 3, EntranceScore = 91.5m, ScholarshipPercentage = 25m, FeeCleared = true, DepartmentId = csDept.Id
            },
            new()
            {
                RollNumber = "CS2024002", FullName = "Priya Patel", Email = "priya.patel@campusconnect.edu",
                PhoneNumber = "9876543211", DateOfBirth = new DateTime(2005, 9, 22), AdmissionDate = new DateTime(2024, 8, 1),
                CurrentSemester = 3, EntranceScore = 84.0m, ScholarshipPercentage = 10m, FeeCleared = true, DepartmentId = csDept.Id
            },
            new()
            {
                RollNumber = "EC2024001", FullName = "Rohan Verma", Email = "rohan.verma@campusconnect.edu",
                PhoneNumber = "9876543212", DateOfBirth = new DateTime(2005, 1, 18), AdmissionDate = new DateTime(2024, 8, 2),
                CurrentSemester = 3, EntranceScore = 78.0m, ScholarshipPercentage = 0m, FeeCleared = false, DepartmentId = ecDept.Id
            },
            new()
            {
                RollNumber = "ME2024001", FullName = "Meera Krishnan", Email = "meera.krishnan@campusconnect.edu",
                PhoneNumber = "9876543213", DateOfBirth = new DateTime(2005, 6, 30), AdmissionDate = new DateTime(2024, 8, 3),
                CurrentSemester = 3, EntranceScore = 88.5m, ScholarshipPercentage = 15m, FeeCleared = true, DepartmentId = meDept.Id
            }
        };
        context.Students.AddRange(students);
        await context.SaveChangesAsync();

        var courses = new List<Course>
        {
            new() { CourseCode = "CS301", Title = "Data Structures & Algorithms", Credits = 4, Semester = 3, FacultyName = "Prof. Kavita Menon", ScheduleSlot = "Mon/Wed 09:00-10:30", DepartmentId = csDept.Id },
            new() { CourseCode = "CS302", Title = "Database Management Systems", Credits = 4, Semester = 3, FacultyName = "Prof. Rajesh Kulkarni", ScheduleSlot = "Tue/Thu 10:30-12:00", DepartmentId = csDept.Id },
            new() { CourseCode = "CS303", Title = "Cloud & Microservices Architecture", Credits = 3, Semester = 3, FacultyName = "Dr. Ananya Rao", ScheduleSlot = "Fri 14:00-16:00", DepartmentId = csDept.Id },
            new() { CourseCode = "EC301", Title = "Digital Signal Processing", Credits = 4, Semester = 3, FacultyName = "Dr. Vikram Iyer", ScheduleSlot = "Mon/Wed 11:00-12:30", DepartmentId = ecDept.Id },
            new() { CourseCode = "ME301", Title = "Thermodynamics II", Credits = 4, Semester = 3, FacultyName = "Dr. Suresh Nair", ScheduleSlot = "Tue/Thu 09:00-10:30", DepartmentId = meDept.Id }
        };
        context.Courses.AddRange(courses);
        await context.SaveChangesAsync();

        var enrolments = new List<Enrolment>
        {
            new() { StudentId = students[0].Id, CourseId = courses[0].Id, Status = "Active" },
            new() { StudentId = students[0].Id, CourseId = courses[1].Id, Status = "Active" },
            new() { StudentId = students[0].Id, CourseId = courses[2].Id, Status = "Active" },
            new() { StudentId = students[1].Id, CourseId = courses[0].Id, Status = "Active" },
            new() { StudentId = students[1].Id, CourseId = courses[1].Id, Status = "Active" },
            new() { StudentId = students[2].Id, CourseId = courses[3].Id, Status = "Active" },
            new() { StudentId = students[3].Id, CourseId = courses[4].Id, Status = "Active" }
        };
        context.Enrolments.AddRange(enrolments);

        var baseDate = DateTime.UtcNow.Date.AddDays(-12);
        var attendances = new List<Attendance>();
        for (int i = 0; i < 10; i++)
        {
            var date = baseDate.AddDays(i);
            // Aarav: 90% in CS301, 80% in CS302, 80% in CS303 (Eligible)
            attendances.Add(new Attendance { StudentId = students[0].Id, CourseId = courses[0].Id, AttendanceDate = date, IsPresent = i != 2 });
            attendances.Add(new Attendance { StudentId = students[0].Id, CourseId = courses[1].Id, AttendanceDate = date, IsPresent = i < 8 });
            attendances.Add(new Attendance { StudentId = students[0].Id, CourseId = courses[2].Id, AttendanceDate = date, IsPresent = i != 4 && i != 8 });

            // Priya: 60% in CS301 (Shortage!), 70% in CS302 (Condonation window)
            attendances.Add(new Attendance { StudentId = students[1].Id, CourseId = courses[0].Id, AttendanceDate = date, IsPresent = i < 6 });
            attendances.Add(new Attendance { StudentId = students[1].Id, CourseId = courses[1].Id, AttendanceDate = date, IsPresent = i < 7 });

            // Rohan: 70% in EC301 + Fee not cleared
            attendances.Add(new Attendance { StudentId = students[2].Id, CourseId = courses[3].Id, AttendanceDate = date, IsPresent = i < 7 });

            // Meera: 90% in ME301
            attendances.Add(new Attendance { StudentId = students[3].Id, CourseId = courses[4].Id, AttendanceDate = date, IsPresent = i != 0 });
        }
        context.Attendances.AddRange(attendances);

        var exams = new List<Exam>
        {
            new() { Title = "Mid-Term Assessment", CourseId = courses[0].Id, ExamDate = DateTime.UtcNow.Date.AddDays(-15), MaxMarks = 100, IsPublished = true },
            new() { Title = "Mid-Term Assessment", CourseId = courses[1].Id, ExamDate = DateTime.UtcNow.Date.AddDays(-14), MaxMarks = 100, IsPublished = true },
            new() { Title = "Mid-Term Assessment", CourseId = courses[3].Id, ExamDate = DateTime.UtcNow.Date.AddDays(-10), MaxMarks = 100, IsPublished = true },
            new() { Title = "Mid-Term Assessment", CourseId = courses[4].Id, ExamDate = DateTime.UtcNow.Date.AddDays(-9), MaxMarks = 100, IsPublished = true }
        };
        context.Exams.AddRange(exams);
        await context.SaveChangesAsync();

        context.Results.AddRange(
            new Result { ExamId = exams[0].Id, StudentId = students[0].Id, MarksObtained = 92, Grade = "O", GradePoints = 10.0m },
            new Result { ExamId = exams[1].Id, StudentId = students[0].Id, MarksObtained = 85, Grade = "A+", GradePoints = 9.0m },
            new Result { ExamId = exams[0].Id, StudentId = students[1].Id, MarksObtained = 74, Grade = "A", GradePoints = 8.0m },
            new Result { ExamId = exams[1].Id, StudentId = students[1].Id, MarksObtained = 68, Grade = "B+", GradePoints = 7.0m },
            new Result { ExamId = exams[2].Id, StudentId = students[2].Id, MarksObtained = 62, Grade = "B+", GradePoints = 7.0m },
            new Result { ExamId = exams[3].Id, StudentId = students[3].Id, MarksObtained = 88, Grade = "A+", GradePoints = 9.0m }
        );

        await context.SaveChangesAsync();
    }
}
