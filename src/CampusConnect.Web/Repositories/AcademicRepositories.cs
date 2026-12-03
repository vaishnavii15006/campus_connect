using System.Linq.Expressions;
using CampusConnect.Web.Data;
using CampusConnect.Web.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Web.Repositories;

public class EfRepository<T>(CampusConnectDbContext db) : IRepository<T> where T : class
{
    protected readonly CampusConnectDbContext Db = db;
    protected readonly DbSet<T> Set = db.Set<T>();

    public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await Set.FindAsync([id], ct);

    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        await Set.AsNoTracking().Where(predicate).ToListAsync(ct);

    public async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        await Set.AnyAsync(predicate, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await Set.AddAsync(entity, ct);

    public async Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct = default) =>
        await Set.AddRangeAsync(entities, ct);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        await Db.SaveChangesAsync(ct);
}

public interface IStudentRepository : IRepository<Student>
{
    Task<IReadOnlyList<Student>> SearchWithDepartmentAsync(string? query, int? departmentId, CancellationToken ct = default);
    Task<Student?> GetDetailedByIdAsync(int id, CancellationToken ct = default);
    Task<Student?> GetByRollNumberAsync(string rollNumber, CancellationToken ct = default);
}

public class StudentRepository(CampusConnectDbContext db) : EfRepository<Student>(db), IStudentRepository
{
    public async Task<IReadOnlyList<Student>> SearchWithDepartmentAsync(string? query, int? departmentId, CancellationToken ct = default)
    {
        var q = Db.Students
            .AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Results).ThenInclude(r => r.Exam).ThenInclude(e => e!.Course)
            .AsQueryable();

        if (departmentId.HasValue && departmentId.Value > 0)
        {
            q = q.Where(s => s.DepartmentId == departmentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(s =>
                s.FullName.Contains(term) ||
                s.RollNumber.Contains(term) ||
                s.Email.Contains(term));
        }

        return await q.OrderBy(s => s.RollNumber).ToListAsync(ct);
    }

    public async Task<Student?> GetDetailedByIdAsync(int id, CancellationToken ct = default) =>
        await Db.Students
            .Include(s => s.Department)
            .Include(s => s.Enrolments).ThenInclude(e => e.Course)
            .Include(s => s.Attendances).ThenInclude(a => a.Course)
            .Include(s => s.Results).ThenInclude(r => r.Exam).ThenInclude(e => e!.Course)
            .Include(s => s.FeePayments)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<Student?> GetByRollNumberAsync(string rollNumber, CancellationToken ct = default) =>
        await Db.Students
            .Include(s => s.Department)
            .Include(s => s.Enrolments).ThenInclude(e => e.Course)
            .Include(s => s.Attendances).ThenInclude(a => a.Course)
            .Include(s => s.Results).ThenInclude(r => r.Exam).ThenInclude(e => e!.Course)
            .FirstOrDefaultAsync(s => s.RollNumber == rollNumber, ct);
}

public interface ICourseRepository : IRepository<Course>
{
    Task<IReadOnlyList<Course>> GetAllWithDepartmentAndEnrolmentsAsync(CancellationToken ct = default);
    Task<Course?> GetDetailedByIdAsync(int id, CancellationToken ct = default);
}

public class CourseRepository(CampusConnectDbContext db) : EfRepository<Course>(db), ICourseRepository
{
    public async Task<IReadOnlyList<Course>> GetAllWithDepartmentAndEnrolmentsAsync(CancellationToken ct = default) =>
        await Db.Courses
            .AsNoTracking()
            .Include(c => c.Department)
            .Include(c => c.Enrolments)
            .OrderBy(c => c.CourseCode)
            .ToListAsync(ct);

    public async Task<Course?> GetDetailedByIdAsync(int id, CancellationToken ct = default) =>
        await Db.Courses
            .Include(c => c.Department)
            .Include(c => c.Enrolments).ThenInclude(e => e.Student)
            .Include(c => c.Exams)
            .FirstOrDefaultAsync(c => c.Id == id, ct);
}

public interface IAttendanceRepository : IRepository<Attendance>
{
    Task<IReadOnlyList<Attendance>> GetAllWithDetailsAsync(int? courseId = null, CancellationToken ct = default);
    Task<IReadOnlyList<Attendance>> GetByCourseAndDateAsync(int courseId, DateTime date, CancellationToken ct = default);
}

public class AttendanceRepository(CampusConnectDbContext db) : EfRepository<Attendance>(db), IAttendanceRepository
{
    public async Task<IReadOnlyList<Attendance>> GetAllWithDetailsAsync(int? courseId = null, CancellationToken ct = default)
    {
        var q = Db.Attendances
            .AsNoTracking()
            .Include(a => a.Student).ThenInclude(s => s!.Department)
            .Include(a => a.Course)
            .AsQueryable();

        if (courseId.HasValue && courseId.Value > 0)
        {
            q = q.Where(a => a.CourseId == courseId.Value);
        }

        return await q.OrderByDescending(a => a.AttendanceDate).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Attendance>> GetByCourseAndDateAsync(int courseId, DateTime date, CancellationToken ct = default) =>
        await Db.Attendances
            .Where(a => a.CourseId == courseId && a.AttendanceDate == date.Date)
            .ToListAsync(ct);
}

public interface IExamRepository : IRepository<Exam>
{
    Task<IReadOnlyList<Exam>> GetAllWithCourseAndResultsAsync(CancellationToken ct = default);
    Task<Exam?> GetDetailedByIdAsync(int id, CancellationToken ct = default);
}

public class ExamRepository(CampusConnectDbContext db) : EfRepository<Exam>(db), IExamRepository
{
    public async Task<IReadOnlyList<Exam>> GetAllWithCourseAndResultsAsync(CancellationToken ct = default) =>
        await Db.Exams
            .AsNoTracking()
            .Include(e => e.Course).ThenInclude(c => c!.Department)
            .Include(e => e.Results)
            .OrderByDescending(e => e.ExamDate)
            .ToListAsync(ct);

    public async Task<Exam?> GetDetailedByIdAsync(int id, CancellationToken ct = default) =>
        await Db.Exams
            .Include(e => e.Course).ThenInclude(c => c!.Enrolments).ThenInclude(en => en.Student)
            .Include(e => e.Results).ThenInclude(r => r.Student)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
}
