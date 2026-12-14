namespace HrAttendance.Domain.Shifts;

/// <summary>
/// A shift definition. A shift whose end time is at or before its start time
/// runs past midnight; <see cref="CrossesMidnight"/> makes that explicit so the
/// calculator does not have to guess.
/// </summary>
public class Shift
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    /// <summary>Break minutes deducted from worked time (unpaid break).</summary>
    public int BreakMinutes { get; set; }

    public bool CrossesMidnight => EndTime <= StartTime;

    public TimeSpan Duration => (CrossesMidnight ? TimeSpan.FromDays(1) - StartTime + EndTime : EndTime - StartTime);

    public int DurationMinutes => (int)Duration.TotalMinutes - BreakMinutes;

    /// <summary>The moment this shift starts on the given date.</summary>
    public DateTime StartOn(DateTime date) => date.Date + StartTime;

    /// <summary>The moment this shift ends, which is the next day for a night shift.</summary>
    public DateTime EndOn(DateTime date) => CrossesMidnight
        ? date.Date.AddDays(1) + EndTime
        : date.Date + EndTime;
}
