namespace CampusConnect.Shared.Events;

/// <summary>
/// Integration event published via Azure Service Bus when exam results are published.
/// </summary>
public sealed class ResultPublishedEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public int ExamId { get; init; }
    public string ExamTitle { get; init; } = string.Empty;
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public IReadOnlyList<StudentResultNotificationItem> StudentResults { get; init; } = [];
}

public sealed record StudentResultNotificationItem(
    int StudentId,
    string RollNumber,
    string StudentName,
    string StudentEmail,
    decimal MarksObtained,
    decimal MaxMarks,
    string Grade);
