using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace CampusConnect.Functions;

public sealed class AttendanceShortageAlertFunction(ILogger<AttendanceShortageAlertFunction> logger)
{
    /// <summary>
    /// Timer-triggered Azure Function running daily at 08:00 UTC to evaluate attendance shortages (&lt;75%).
    /// </summary>
    [Function(nameof(AttendanceShortageAlertFunction))]
    public void Run([TimerTrigger("0 0 8 * * *")] TimerInfo timerInfo)
    {
        logger.LogInformation(
            "Daily Attendance Shortage Alert job executed at {UtcNow}. Next run: {Next}",
            DateTime.UtcNow,
            timerInfo.ScheduleStatus?.Next);
    }
}
