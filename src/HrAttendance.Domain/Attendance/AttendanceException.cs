namespace HrAttendance.Domain.Attendance;

/// <summary>A day a manager has to look at, with its decision.</summary>
public class AttendanceException
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime Date { get; set; }
    public AttendanceExceptionType Type { get; set; }
    public string Description { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string DecisionNote { get; set; } = string.Empty;

    public static AttendanceException FromNote(int employeeId, DateTime date, AttendanceExceptionNote note) => new()
    {
        EmployeeId = employeeId,
        Date = date.Date,
        Type = note.Type,
        Description = note.Description
    };
}
