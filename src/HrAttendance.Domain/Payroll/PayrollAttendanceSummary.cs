namespace HrAttendance.Domain.Payroll;

/// <summary>
/// One employee's attendance for a payroll period. Payroll is computed from
/// these numbers, never from raw logs, so a disputed punch never changes a
/// payslip on its own.
/// </summary>
public class PayrollAttendanceSummary
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int PresentDays { get; set; }
    public int LateDays { get; set; }
    public int HalfDays { get; set; }
    public int AbsentDays { get; set; }
    public int PaidLeaveDays { get; set; }
    public int UnpaidLeaveDays { get; set; }
    public int HolidayDays { get; set; }
    public int MissionDays { get; set; }
    public int RemoteDays { get; set; }
    public int MissingPunchDays { get; set; }
    public int TotalLateMinutes { get; set; }
    public int TotalOvertimeMinutes { get; set; }
    public int UnresolvedExceptions { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    public decimal PayableDays => PresentDays + LateDays + RemoteDays + MissionDays + HolidayDays
                                  + PaidLeaveDays + HalfDays * 0.5m;
}
