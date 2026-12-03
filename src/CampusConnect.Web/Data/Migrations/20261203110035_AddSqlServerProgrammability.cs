using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusConnect.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSqlServerProgrammability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER FUNCTION dbo.fn_CalculateStudentGPA(@StudentId INT)
                RETURNS DECIMAL(4,2)
                AS
                BEGIN
                    DECLARE @Gpa DECIMAL(4,2);
                    SELECT @Gpa = CASE
                        WHEN SUM(ISNULL(c.Credits, 3)) = 0 THEN 0.00
                        ELSE CAST(ROUND(SUM(r.GradePoints * ISNULL(c.Credits, 3)) / CAST(SUM(ISNULL(c.Credits, 3)) AS DECIMAL(10,2)), 2) AS DECIMAL(4,2))
                    END
                    FROM dbo.Results r
                    INNER JOIN dbo.Exams e ON r.ExamId = e.Id
                    INNER JOIN dbo.Courses c ON e.CourseId = c.Id
                    WHERE r.StudentId = @StudentId;

                    RETURN ISNULL(@Gpa, 0.00);
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW dbo.vw_AttendanceShortageReport
                AS
                SELECT
                    s.Id AS StudentId,
                    s.RollNumber,
                    s.FullName AS StudentName,
                    d.Code AS DepartmentCode,
                    c.Id AS CourseId,
                    c.CourseCode,
                    c.Title AS CourseTitle,
                    SUM(CASE WHEN a.IsPresent = 1 THEN 1 ELSE 0 END) AS AttendedClasses,
                    COUNT(a.Id) AS TotalClasses,
                    CAST(ROUND(
                        CASE WHEN COUNT(a.Id) = 0 THEN 100.0
                        ELSE (SUM(CASE WHEN a.IsPresent = 1 THEN 1.0 ELSE 0.0 END) / COUNT(a.Id)) * 100.0 END, 2) AS DECIMAL(5,2)) AS AttendancePercentage
                FROM dbo.Attendances a
                INNER JOIN dbo.Students s ON a.StudentId = s.Id
                INNER JOIN dbo.Departments d ON s.DepartmentId = d.Id
                INNER JOIN dbo.Courses c ON a.CourseId = c.Id
                GROUP BY s.Id, s.RollNumber, s.FullName, d.Code, c.Id, c.CourseCode, c.Title
                HAVING (SUM(CASE WHEN a.IsPresent = 1 THEN 1.0 ELSE 0.0 END) / NULLIF(COUNT(a.Id), 0)) * 100.0 < 75.0;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.sp_GetStudentTranscript
                    @StudentId INT
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT
                        s.Id,
                        s.RollNumber,
                        s.FullName,
                        s.Email,
                        d.Code AS DepartmentCode,
                        d.Name AS DepartmentName,
                        s.CurrentSemester,
                        dbo.fn_CalculateStudentGPA(s.Id) AS GPA
                    FROM dbo.Students s
                    INNER JOIN dbo.Departments d ON s.DepartmentId = d.Id
                    WHERE s.Id = @StudentId;

                    SELECT
                        c.CourseCode,
                        c.Title AS CourseTitle,
                        c.Credits,
                        e.Title AS ExamTitle,
                        r.MarksObtained,
                        e.MaxMarks,
                        r.Grade,
                        r.GradePoints
                    FROM dbo.Results r
                    INNER JOIN dbo.Exams e ON r.ExamId = e.Id
                    INNER JOIN dbo.Courses c ON e.CourseId = c.Id
                    WHERE r.StudentId = @StudentId
                    ORDER BY c.CourseCode;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.tr_Results_UpdateAuditAndGrade
                ON dbo.Results
                AFTER INSERT, UPDATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    INSERT INTO dbo.AuditLogs (ActionName, EntityName, Details, PerformedBy, CreatedAtUtc)
                    SELECT
                        'ResultRecorded',
                        'Result',
                        CONCAT('StudentId=', i.StudentId, ', ExamId=', i.ExamId, ', Marks=', i.MarksObtained, ', Grade=', i.Grade),
                        'SQLTrigger',
                        SYSUTCDATETIME()
                    FROM inserted i;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.tr_Results_UpdateAuditAndGrade;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.sp_GetStudentTranscript;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_AttendanceShortageReport;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS dbo.fn_CalculateStudentGPA;");
        }
    }
}
