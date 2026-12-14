using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Payroll;
using HrAttendance.Domain.Scheduling;

namespace HrAttendance.Domain.Tests;

public class PayrollAndScheduleTests
{
    private static DailyAttendance Day(AttendanceStatus status, int overtime = 0, int late = 0,
        LeaveType? leave = null) => new()
    {
        EmployeeId = 1,
        Date = TestData.Monday,
        Status = status,
        OvertimeMinutes = overtime,
        LateMinutes = late,
        LeaveType = leave
    };

    [Fact]
    public void A_summary_counts_each_status_once()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(6),
            new[]
            {
                Day(AttendanceStatus.Present), Day(AttendanceStatus.Late, late: 20),
                Day(AttendanceStatus.HalfDay), Day(AttendanceStatus.Absent),
                Day(AttendanceStatus.OnLeave, leave: LeaveType.Annual),
                Day(AttendanceStatus.OnLeave, leave: LeaveType.Unpaid),
                Day(AttendanceStatus.Holiday)
            });

        Assert.Equal(1, summary.PresentDays);
        Assert.Equal(1, summary.LateDays);
        Assert.Equal(1, summary.HalfDays);
        Assert.Equal(1, summary.AbsentDays);
        Assert.Equal(1, summary.PaidLeaveDays);
        Assert.Equal(1, summary.UnpaidLeaveDays);
        Assert.Equal(1, summary.HolidayDays);
        Assert.Equal(20, summary.TotalLateMinutes);
    }

    [Fact]
    public void Payable_days_count_a_half_day_as_half()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(6),
            new[] { Day(AttendanceStatus.Present), Day(AttendanceStatus.HalfDay) });

        Assert.Equal(1.5m, summary.PayableDays);
    }

    [Fact]
    public void Pay_is_the_day_rate_times_payable_days_plus_overtime()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(29),
            Enumerable.Range(0, 20).Select(_ => Day(AttendanceStatus.Present, overtime: 0)));

        var pay = PayrollCalculator.CalculatePay(12000m, summary, periodDays: 30);

        Assert.Equal(400m, pay.DayRate);
        Assert.Equal(20m, pay.PayableDays);
        Assert.Equal(8000m, pay.GrossPay);
        Assert.Equal(0m, pay.OvertimePay);
        Assert.Equal(8000m, pay.TotalPay);
    }

    [Fact]
    public void Overtime_is_paid_at_the_hourly_rate_with_the_multiplier()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(29),
            new[] { Day(AttendanceStatus.Present, overtime: 120) });

        var pay = PayrollCalculator.CalculatePay(12000m, summary, periodDays: 30, overtimeMultiplier: 1.5m);

        // hourly = 12000 / (30 * 8) = 50, two hours at 1.5 = 150
        Assert.Equal(150m, pay.OvertimePay);
    }

    [Fact]
    public void A_late_deduction_per_minute_is_applied()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(29),
            new[] { Day(AttendanceStatus.Present), Day(AttendanceStatus.Late, late: 30) });

        var pay = PayrollCalculator.CalculatePay(12000m, summary, 30, lateDeductionPerMinute: 2m);

        Assert.Equal(60m, pay.LateDeduction);
    }

    [Fact]
    public void Pay_never_goes_negative()
    {
        var summary = PayrollCalculator.Summarise(1, TestData.Monday, TestData.Monday.AddDays(29),
            new[] { Day(AttendanceStatus.Present), Day(AttendanceStatus.Late, late: 600) });

        var pay = PayrollCalculator.CalculatePay(1000m, summary, 30, lateDeductionPerMinute: 100m);

        Assert.Equal(0m, pay.TotalPay);
    }

    [Fact]
    public void A_fixed_schedule_returns_its_shift_on_any_day_it_covers()
    {
        var schedule = new EmployeeSchedule
        {
            EmployeeId = 1,
            ShiftId = 1,
            Shift = TestData.DayShift(),
            EffectiveFrom = TestData.Monday,
            EffectiveTo = TestData.Monday.AddDays(30)
        };

        Assert.Equal(TestData.DayShift().Name, schedule.ShiftFor(TestData.Monday.AddDays(3))!.Name);
        Assert.Null(schedule.ShiftFor(TestData.Monday.AddDays(40)));
    }

    [Fact]
    public void A_rotating_schedule_changes_shift_by_week()
    {
        var day = TestData.DayShift();
        var night = TestData.NightShift();
        var schedule = new EmployeeSchedule
        {
            EmployeeId = 1,
            ShiftId = day.Id,
            Shift = day,
            EffectiveFrom = TestData.Monday,
            RotationDays = 7,
            Rotation = new List<HrAttendance.Domain.Shifts.Shift> { day, night }
        };

        Assert.Equal(day.Name, schedule.ShiftFor(TestData.Monday)!.Name);
        Assert.Equal(day.Name, schedule.ShiftFor(TestData.Monday.AddDays(6))!.Name);
        Assert.Equal(night.Name, schedule.ShiftFor(TestData.Monday.AddDays(7))!.Name);
        Assert.Equal(night.Name, schedule.ShiftFor(TestData.Monday.AddDays(13))!.Name);
        Assert.Equal(day.Name, schedule.ShiftFor(TestData.Monday.AddDays(14))!.Name);
    }

    [Fact]
    public void A_night_shift_duration_spans_midnight()
    {
        var night = TestData.NightShift();
        Assert.True(night.CrossesMidnight);
        Assert.Equal(480, night.DurationMinutes);
    }
}
