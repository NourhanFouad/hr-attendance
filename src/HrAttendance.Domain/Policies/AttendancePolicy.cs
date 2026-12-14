namespace HrAttendance.Domain.Policies;

/// <summary>
/// The rules a company applies to a day. Every threshold the calculator uses is
/// here, so a policy change is a data change rather than a code change.
/// </summary>
public class AttendancePolicy
{
    public int Id { get; set; }
    public string Name { get; set; } = "Default";

    /// <summary>Minutes after the shift start before lateness counts.</summary>
    public int GraceMinutesIn { get; set; } = 10;

    /// <summary>Minutes before the shift end that are not counted as leaving early.</summary>
    public int GraceMinutesOut { get; set; } = 5;

    /// <summary>How many worked minutes make a full day before lateness matters.</summary>
    public int FullDayMinutes { get; set; } = 480;

    /// <summary>Below this many worked minutes the day is a half day.</summary>
    public int HalfDayThresholdMinutes { get; set; } = 240;

    /// <summary>Below this many worked minutes the day is an absence.</summary>
    public int MinimumPresenceMinutes { get; set; } = 60;

    /// <summary>Overtime is only counted beyond this many minutes over the shift.</summary>
    public int OvertimeAfterMinutes { get; set; } = 30;

    /// <summary>When true, overtime needs an approved request before it is paid.</summary>
    public bool RequiresOvertimeApproval { get; set; }

    /// <summary>How far before the shift a device log may sit and still belong to it.</summary>
    public int LogWindowBeforeMinutes { get; set; } = 240;

    /// <summary>How far after the shift end a log may sit and still belong to it.</summary>
    public int LogWindowAfterMinutes { get; set; } = 360;

    /// <summary>Two logs closer than this are treated as the same punch.</summary>
    public int DuplicateToleranceSeconds { get; set; } = 60;
}
