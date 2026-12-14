namespace HrAttendance.Domain.Attendance;

/// <summary>One raw punch as it came off the device, before any cleaning.</summary>
public class AttendanceLog
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime Timestamp { get; set; }
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>Optional direction from the device: "in", "out" or empty when unknown.</summary>
    public string Direction { get; set; } = string.Empty;

    public bool IsCheckIn => Direction.Equals("in", StringComparison.OrdinalIgnoreCase);
    public bool IsCheckOut => Direction.Equals("out", StringComparison.OrdinalIgnoreCase);
}
