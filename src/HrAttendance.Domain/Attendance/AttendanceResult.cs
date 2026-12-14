namespace HrAttendance.Domain.Attendance;

public enum AttendanceStatus
{
    Present = 1,
    Late = 2,
    EarlyLeave = 3,
    HalfDay = 4,
    Absent = 5,
    OnLeave = 6,
    Holiday = 7,
    Mission = 8,
    Remote = 9,
    MissingPunch = 10
}

public enum AttendanceExceptionType
{
    MissingCheckIn = 1,
    MissingCheckOut = 2,
    DuplicateLog = 3,
    LateArrival = 4,
    EarlyLeave = 5,
    UnapprovedOvertime = 6,
    Absence = 7,
    ManualAdjustment = 8
}

/// <summary>A problem the day raised, kept with the day so a manager can decide on it.</summary>
public sealed record AttendanceExceptionNote(AttendanceExceptionType Type, string Description);

/// <summary>
/// The outcome of one employee-day. The graded method returns exactly this.
/// </summary>
public sealed class AttendanceResult
{
    public int EmployeeId { get; init; }
    public DateTime Date { get; init; }
    public int ShiftId { get; init; }
    public AttendanceStatus Status { get; init; }

    public DateTime? CheckIn { get; init; }
    public DateTime? CheckOut { get; init; }

    public int WorkedMinutes { get; init; }
    public int ScheduledMinutes { get; init; }
    public int LateMinutes { get; init; }
    public int EarlyLeaveMinutes { get; init; }
    public int OvertimeMinutes { get; init; }
    public int PermissionMinutes { get; init; }

    public bool IsAbsent => Status == AttendanceStatus.Absent;
    public bool IsHalfDay => Status == AttendanceStatus.HalfDay;

    public LeaveType? LeaveType { get; init; }

    public IReadOnlyList<AttendanceExceptionNote> Exceptions { get; init; } = Array.Empty<AttendanceExceptionNote>();
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    public bool NeedsManagerApproval => Exceptions.Any(e =>
        e.Type is AttendanceExceptionType.MissingCheckIn
            or AttendanceExceptionType.MissingCheckOut
            or AttendanceExceptionType.DuplicateLog
            or AttendanceExceptionType.ManualAdjustment);

    public bool CountsAsPaidDay => Status is AttendanceStatus.Present or AttendanceStatus.Late
        or AttendanceStatus.EarlyLeave or AttendanceStatus.Remote or AttendanceStatus.Mission
        or AttendanceStatus.HalfDay;
}
