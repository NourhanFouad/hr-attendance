using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Shifts;

namespace HrAttendance.Domain.Tests;

/// <summary>Small builders so each test reads as the situation it describes.</summary>
internal static class TestData
{
    public static readonly DateTime Monday = new(2026, 3, 2, 0, 0, 0, DateTimeKind.Unspecified);

    public static Employee Employee(int id = 1) => new()
    {
        Id = id,
        EmployeeCode = "EMP-001",
        FullName = "Sara Adel",
        Department = "Operations",
        HireDate = new DateTime(2024, 1, 15),
        DeviceUserId = "1001"
    };

    public static Shift DayShift() => new()
    {
        Id = 1,
        Name = "Day 09:00-17:00",
        StartTime = new TimeSpan(9, 0, 0),
        EndTime = new TimeSpan(17, 0, 0)
    };

    public static Shift NightShift() => new()
    {
        Id = 2,
        Name = "Night 22:00-06:00",
        StartTime = new TimeSpan(22, 0, 0),
        EndTime = new TimeSpan(6, 0, 0)
    };

    public static AttendancePolicy Policy() => new()
    {
        Id = 1,
        Name = "Default",
        GraceMinutesIn = 10,
        GraceMinutesOut = 5,
        FullDayMinutes = 480,
        HalfDayThresholdMinutes = 240,
        MinimumPresenceMinutes = 60,
        OvertimeAfterMinutes = 30,
        RequiresOvertimeApproval = false
    };

    public static AttendanceLog Punch(DateTime when, string direction = "") => new()
    {
        EmployeeId = 1,
        Timestamp = when,
        DeviceId = "DEV-1",
        Direction = direction
    };

    public static LeaveRequest Leave(LeaveType type, DateTime date, RequestStatus status = RequestStatus.Approved) => new()
    {
        EmployeeId = 1,
        Type = type,
        FromDate = date.Date,
        ToDate = date.Date,
        Status = status
    };

    public static Permission Permission(PermissionKind kind, DateTime date, TimeSpan from, TimeSpan to,
        RequestStatus status = RequestStatus.Approved) => new()
    {
        EmployeeId = 1,
        Kind = kind,
        Date = date.Date,
        FromTime = from,
        ToTime = to,
        Status = status
    };

    public static AttendanceResult Calculate(
        DateTime? date = null,
        Shift? shift = null,
        AttendancePolicy? policy = null,
        List<AttendanceLog>? logs = null,
        List<LeaveRequest>? leaves = null,
        List<Permission>? permissions = null)
    {
        var calculator = new AttendanceCalculator();
        return calculator.CalculateDailyAttendance(
            Employee(),
            date ?? Monday,
            shift ?? DayShift(),
            policy ?? Policy(),
            logs ?? new List<AttendanceLog>(),
            leaves ?? new List<LeaveRequest>(),
            permissions ?? new List<Permission>());
    }

    public static DateTime At(int hour, int minute = 0, int dayOffset = 0) =>
        Monday.AddDays(dayOffset).AddHours(hour).AddMinutes(minute);
}
