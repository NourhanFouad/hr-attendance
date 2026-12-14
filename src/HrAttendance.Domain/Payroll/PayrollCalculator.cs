using HrAttendance.Domain.Attendance;

namespace HrAttendance.Domain.Payroll;

/// <summary>
/// Turns decided days into a payroll summary and then into money. It reads only
/// <see cref="DailyAttendance"/> rows, which is the point of the design: payroll
/// never sees a raw punch.
/// </summary>
public static class PayrollCalculator
{
    public static PayrollAttendanceSummary Summarise(
        int employeeId,
        DateTime periodStart,
        DateTime periodEnd,
        IEnumerable<DailyAttendance> days,
        int unresolvedExceptions = 0)
    {
        var summary = new PayrollAttendanceSummary
        {
            EmployeeId = employeeId,
            PeriodStart = periodStart.Date,
            PeriodEnd = periodEnd.Date,
            UnresolvedExceptions = unresolvedExceptions
        };

        foreach (var day in days)
        {
            switch (day.Status)
            {
                case AttendanceStatus.Present:
                    summary.PresentDays++;
                    break;
                case AttendanceStatus.Late:
                    summary.LateDays++;
                    break;
                case AttendanceStatus.EarlyLeave:
                    summary.PresentDays++;
                    break;
                case AttendanceStatus.HalfDay:
                    summary.HalfDays++;
                    break;
                case AttendanceStatus.Absent:
                    summary.AbsentDays++;
                    break;
                case AttendanceStatus.OnLeave:
                    if (day.LeaveType == LeaveType.Unpaid)
                    {
                        summary.UnpaidLeaveDays++;
                    }
                    else
                    {
                        summary.PaidLeaveDays++;
                    }

                    break;
                case AttendanceStatus.Holiday:
                    summary.HolidayDays++;
                    break;
                case AttendanceStatus.Mission:
                    summary.MissionDays++;
                    break;
                case AttendanceStatus.Remote:
                    summary.RemoteDays++;
                    break;
                case AttendanceStatus.MissingPunch:
                    summary.MissingPunchDays++;
                    break;
            }

            summary.TotalLateMinutes += day.LateMinutes;
            summary.TotalOvertimeMinutes += day.OvertimeMinutes;
        }

        return summary;
    }

    /// <summary>
    /// A simple money calculation: a day rate from the monthly salary and the
    /// period length, unpaid days deducted, overtime paid at an hourly rate with
    /// a multiplier.
    /// </summary>
    public static PayrollAmount CalculatePay(
        decimal monthlySalary,
        PayrollAttendanceSummary summary,
        int periodDays,
        decimal overtimeMultiplier = 1.5m,
        decimal lateDeductionPerMinute = 0m)
    {
        if (periodDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(periodDays), "A period needs at least one day.");
        }

        var dayRate = monthlySalary / periodDays;
        var gross = dayRate * summary.PayableDays;
        var hourlyRate = monthlySalary / (periodDays * 8m);
        var overtime = summary.TotalOvertimeMinutes / 60m * hourlyRate * overtimeMultiplier;
        var lateDeduction = summary.TotalLateMinutes * lateDeductionPerMinute;
        var total = Math.Round(gross + overtime - lateDeduction, 2);

        return new PayrollAmount(
            DayRate: Math.Round(dayRate, 2),
            PayableDays: summary.PayableDays,
            GrossPay: Math.Round(gross, 2),
            OvertimePay: Math.Round(overtime, 2),
            LateDeduction: Math.Round(lateDeduction, 2),
            TotalPay: total < 0 ? 0 : total);
    }
}

public sealed record PayrollAmount(
    decimal DayRate,
    decimal PayableDays,
    decimal GrossPay,
    decimal OvertimePay,
    decimal LateDeduction,
    decimal TotalPay);
