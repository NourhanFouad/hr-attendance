namespace HrAttendance.Domain.Attendance;

/// <summary>The stored result of a calculated day; payroll reads only this table.</summary>
public class DailyAttendance
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime Date { get; set; }
    public int ShiftId { get; set; }
    public AttendanceStatus Status { get; set; }
    public DateTime? CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public int WorkedMinutes { get; set; }
    public int ScheduledMinutes { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public int OvertimeMinutes { get; set; }
    public int PermissionMinutes { get; set; }
    public LeaveType? LeaveType { get; set; }
    public bool IsApproved { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;

    public void Apply(AttendanceResult result)
    {
        Date = result.Date;
        ShiftId = result.ShiftId;
        Status = result.Status;
        CheckIn = result.CheckIn;
        CheckOut = result.CheckOut;
        WorkedMinutes = result.WorkedMinutes;
        ScheduledMinutes = result.ScheduledMinutes;
        LateMinutes = result.LateMinutes;
        EarlyLeaveMinutes = result.EarlyLeaveMinutes;
        OvertimeMinutes = result.OvertimeMinutes;
        PermissionMinutes = result.PermissionMinutes;
        LeaveType = result.LeaveType;
    }
}
