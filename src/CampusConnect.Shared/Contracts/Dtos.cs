namespace CampusConnect.Shared.Contracts;

public record StudentDto(
    int Id,
    string RollNumber,
    string FullName,
    string Email,
    string DepartmentCode,
    string DepartmentName,
    int Semester,
    decimal Gpa,
    bool FeeCleared);

public record AttendanceCourseSummaryDto(
    string CourseCode,
    string CourseTitle,
    int AttendedClasses,
    int TotalClasses,
    double Percentage,
    bool MeetsMinimum75);

public record StudentAttendanceSummaryDto(
    int StudentId,
    string RollNumber,
    string FullName,
    string DepartmentCode,
    double OverallPercentage,
    bool IsEligibleForExams,
    string EligibilityReason,
    IReadOnlyList<AttendanceCourseSummaryDto> Courses);

public record CourseDto(
    int Id,
    string CourseCode,
    string Title,
    int Credits,
    string DepartmentCode,
    int Semester,
    string FacultyName);

public record TimetableSlotDto(
    int Id,
    string CourseCode,
    string CourseTitle,
    string DepartmentCode,
    int Semester,
    string DayOfWeek,
    string TimeSlot,
    string RoomNumber,
    string FacultyName);

public record ExamResultDto(
    int ExamId,
    string ExamTitle,
    string CourseCode,
    string CourseTitle,
    string RollNumber,
    string StudentName,
    decimal MarksObtained,
    decimal MaxMarks,
    string Grade,
    decimal GradePoints,
    bool IsPublished);

public record ExamEligibilityDto(
    string RollNumber,
    string StudentName,
    double OverallAttendancePercentage,
    decimal CurrentGpa,
    bool FeeCleared,
    bool IsEligible,
    string Status,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<AttendanceCourseSummaryDto> CourseBreakdown);
