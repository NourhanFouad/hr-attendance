namespace HrAttendance.Domain.Attendance;

public enum PermissionKind
{
    /// <summary>Time off during the shift, for example a clinic visit.</summary>
    Personal = 1,

    /// <summary>An excuse for arriving late; it waives lateness, not presence.</summary>
    LateArrivalExcuse = 2,

    /// <summary>An excuse for leaving early; it waives the early-leave deduction.</summary>
    EarlyLeaveExcuse = 3
}

/// <summary>A short authorised absence inside the working day.</summary>
public class Permission
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public PermissionKind Kind { get; set; } = PermissionKind.Personal;
    public DateTime Date { get; set; }
    public TimeSpan FromTime { get; set; }
    public TimeSpan ToTime { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public string Reason { get; set; } = string.Empty;

    public int DurationMinutes => (int)Math.Max(0, (ToTime - FromTime).TotalMinutes);
}
