namespace HrAttendance.Domain.Attendance;

/// <summary>Overtime an employee asks to be paid for, decided by a manager.</summary>
public class OvertimeRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime Date { get; set; }
    public int RequestedMinutes { get; set; }
    public int? ApprovedMinutes { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public string Reason { get; set; } = string.Empty;
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
}
