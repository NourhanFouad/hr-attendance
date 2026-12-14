namespace HrAttendance.Domain.Attendance;

public enum LeaveType
{
    Annual = 1,
    Sick = 2,
    Unpaid = 3,
    OfficialHoliday = 4,
    BusinessMission = 5,
    RemoteWork = 6,
    HalfDay = 7
}

public enum RequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3
}

/// <summary>
/// An approved (or requested) leave. Official holidays, business missions and
/// remote-work days travel through this same entity as leave types, which keeps
/// the graded <c>CalculateDailyAttendance</c> signature to one list of "days that
/// are not ordinary working days".
/// </summary>
public class LeaveRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public LeaveType Type { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public string Reason { get; set; } = string.Empty;
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }

    public bool Covers(DateTime date) => date.Date >= FromDate.Date && date.Date <= ToDate.Date;
}
