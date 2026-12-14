using HrAttendance.Domain.Attendance;

namespace HrAttendance.Domain.Tests;

public class AttendanceCalculatorTests
{
    [Fact]
    public void A_full_day_on_time_is_present_with_no_exceptions()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(17, 0))
        });

        Assert.Equal(AttendanceStatus.Present, result.Status);
        Assert.Equal(480, result.WorkedMinutes);
        Assert.Equal(0, result.LateMinutes);
        Assert.Equal(0, result.EarlyLeaveMinutes);
        Assert.Empty(result.Exceptions);
        Assert.True(result.CountsAsPaidDay);
    }

    [Fact]
    public void Arriving_inside_the_grace_period_is_not_late()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 9)),
            TestData.Punch(TestData.At(17, 0))
        });

        Assert.Equal(AttendanceStatus.Present, result.Status);
        Assert.Equal(0, result.LateMinutes);
    }

    [Fact]
    public void Arriving_after_the_grace_period_is_late_by_the_difference()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 40)),
            TestData.Punch(TestData.At(17, 0))
        });

        Assert.Equal(AttendanceStatus.Late, result.Status);
        Assert.Equal(30, result.LateMinutes);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.LateArrival);
    }

    [Fact]
    public void Leaving_before_the_end_is_an_early_leave()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(15, 0))
        });

        Assert.Equal(AttendanceStatus.EarlyLeave, result.Status);
        // Two hours left early, minus the five-minute grace on the way out.
        Assert.Equal(115, result.EarlyLeaveMinutes);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.EarlyLeave);
    }

    [Fact]
    public void A_short_day_below_half_the_shift_is_a_half_day()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(12, 0))
        });

        Assert.Equal(AttendanceStatus.HalfDay, result.Status);
        Assert.Equal(180, result.WorkedMinutes);
    }

    [Fact]
    public void Working_exactly_the_half_day_threshold_is_not_a_half_day()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(13, 0))
        });

        Assert.Equal(AttendanceStatus.EarlyLeave, result.Status);
        Assert.Equal(240, result.WorkedMinutes);
    }

    [Fact]
    public void A_day_below_the_minimum_presence_is_an_absence()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(9, 30))
        });

        Assert.Equal(AttendanceStatus.Absent, result.Status);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.Absence);
        Assert.False(result.CountsAsPaidDay);
    }

    [Fact]
    public void No_punch_at_all_is_an_absence_and_needs_no_approval()
    {
        var result = TestData.Calculate();

        Assert.Equal(AttendanceStatus.Absent, result.Status);
        Assert.False(result.NeedsManagerApproval);
    }

    [Fact]
    public void A_single_morning_punch_is_a_missing_check_out()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0))
        });

        Assert.Equal(AttendanceStatus.MissingPunch, result.Status);
        Assert.NotNull(result.CheckIn);
        Assert.Null(result.CheckOut);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.MissingCheckOut);
        Assert.True(result.NeedsManagerApproval);
    }

    [Fact]
    public void A_single_evening_punch_is_a_missing_check_in()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(16, 30))
        });

        Assert.Equal(AttendanceStatus.MissingPunch, result.Status);
        Assert.Null(result.CheckIn);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.MissingCheckIn);
    }

    [Fact]
    public void Duplicate_punches_are_ignored_and_reported()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(9, 0).AddSeconds(20)),
            TestData.Punch(TestData.At(17, 0))
        });

        Assert.Equal(AttendanceStatus.Present, result.Status);
        Assert.Equal(480, result.WorkedMinutes);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.DuplicateLog);
    }

    [Fact]
    public void Direction_on_the_device_wins_over_time_order()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(17, 0), "out"),
            TestData.Punch(TestData.At(9, 0), "in")
        });

        Assert.Equal(TestData.At(9, 0), result.CheckIn);
        Assert.Equal(TestData.At(17, 0), result.CheckOut);
    }

    [Fact]
    public void A_night_shift_is_calculated_across_midnight()
    {
        var result = TestData.Calculate(
            shift: TestData.NightShift(),
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(22, 0)),
                TestData.Punch(TestData.At(6, 0, dayOffset: 1))
            });

        Assert.Equal(AttendanceStatus.Present, result.Status);
        Assert.Equal(480, result.WorkedMinutes);
        Assert.Equal(TestData.At(22, 0), result.CheckIn);
        Assert.Equal(TestData.At(6, 0, dayOffset: 1), result.CheckOut);
    }

    [Fact]
    public void A_punch_from_the_afternoon_is_not_counted_on_a_night_shift()
    {
        var result = TestData.Calculate(
            shift: TestData.NightShift(),
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(14, 0)),
                TestData.Punch(TestData.At(22, 30)),
                TestData.Punch(TestData.At(6, 0, dayOffset: 1))
            });

        Assert.Equal(TestData.At(22, 30), result.CheckIn);
    }

    [Fact]
    public void An_approved_permission_reduces_worked_time()
    {
        var result = TestData.Calculate(
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(9, 0)),
                TestData.Punch(TestData.At(17, 0))
            },
            permissions: new List<Permission>
            {
                TestData.Permission(PermissionKind.Personal, TestData.Monday,
                    new TimeSpan(12, 0, 0), new TimeSpan(13, 0, 0))
            });

        Assert.Equal(60, result.PermissionMinutes);
        Assert.Equal(420, result.WorkedMinutes);
        Assert.Equal(AttendanceStatus.Present, result.Status);
    }

    [Fact]
    public void A_pending_permission_changes_nothing()
    {
        var result = TestData.Calculate(
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(9, 0)),
                TestData.Punch(TestData.At(17, 0))
            },
            permissions: new List<Permission>
            {
                TestData.Permission(PermissionKind.Personal, TestData.Monday,
                    new TimeSpan(12, 0, 0), new TimeSpan(13, 0, 0), RequestStatus.Pending)
            });

        Assert.Equal(0, result.PermissionMinutes);
        Assert.Equal(480, result.WorkedMinutes);
    }

    [Fact]
    public void A_late_arrival_excuse_waives_the_lateness()
    {
        var result = TestData.Calculate(
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(10, 0)),
                TestData.Punch(TestData.At(18, 0))
            },
            permissions: new List<Permission>
            {
                TestData.Permission(PermissionKind.LateArrivalExcuse, TestData.Monday,
                    new TimeSpan(9, 0, 0), new TimeSpan(10, 0, 0))
            });

        Assert.Equal(0, result.LateMinutes);
        Assert.DoesNotContain(result.Exceptions, e => e.Type == AttendanceExceptionType.LateArrival);
        Assert.Contains(result.Notes, n => n.Contains("excused"));
    }

    [Fact]
    public void An_early_leave_excuse_waives_the_early_leave()
    {
        var result = TestData.Calculate(
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(9, 0)),
                TestData.Punch(TestData.At(15, 0))
            },
            permissions: new List<Permission>
            {
                TestData.Permission(PermissionKind.EarlyLeaveExcuse, TestData.Monday,
                    new TimeSpan(15, 0, 0), new TimeSpan(17, 0, 0))
            });

        Assert.Equal(0, result.EarlyLeaveMinutes);
        Assert.Equal(AttendanceStatus.Present, result.Status);
    }

    [Fact]
    public void An_official_holiday_is_a_holiday_even_without_punches()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.OfficialHoliday, TestData.Monday)
        });

        Assert.Equal(AttendanceStatus.Holiday, result.Status);
        Assert.Empty(result.Exceptions);
    }

    [Fact]
    public void Approved_annual_leave_is_a_paid_leave_day()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.Annual, TestData.Monday)
        });

        Assert.Equal(AttendanceStatus.OnLeave, result.Status);
        Assert.Equal(LeaveType.Annual, result.LeaveType);
        Assert.False(result.IsAbsent);
    }

    [Fact]
    public void Unpaid_leave_is_still_leave_and_keeps_its_type()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.Unpaid, TestData.Monday)
        });

        Assert.Equal(AttendanceStatus.OnLeave, result.Status);
        Assert.Equal(LeaveType.Unpaid, result.LeaveType);
    }

    [Fact]
    public void A_pending_leave_does_not_excuse_an_absence()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.Annual, TestData.Monday, RequestStatus.Pending)
        });

        Assert.Equal(AttendanceStatus.Absent, result.Status);
    }

    [Fact]
    public void A_business_mission_needs_no_punch()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.BusinessMission, TestData.Monday)
        });

        Assert.Equal(AttendanceStatus.Mission, result.Status);
    }

    [Fact]
    public void A_remote_day_without_punches_is_remote_not_absent()
    {
        var result = TestData.Calculate(leaves: new List<LeaveRequest>
        {
            TestData.Leave(LeaveType.RemoteWork, TestData.Monday)
        });

        Assert.Equal(AttendanceStatus.Remote, result.Status);
        Assert.NotEqual(AttendanceStatus.Absent, result.Status);
    }

    [Fact]
    public void A_leave_covering_a_range_includes_the_days_between()
    {
        var leave = new LeaveRequest
        {
            EmployeeId = 1,
            Type = LeaveType.Sick,
            FromDate = TestData.Monday,
            ToDate = TestData.Monday.AddDays(2),
            Status = RequestStatus.Approved
        };

        var middle = TestData.Calculate(date: TestData.Monday.AddDays(1), leaves: new List<LeaveRequest> { leave });
        var after = TestData.Calculate(date: TestData.Monday.AddDays(3), leaves: new List<LeaveRequest> { leave });

        Assert.Equal(AttendanceStatus.OnLeave, middle.Status);
        Assert.Equal(AttendanceStatus.Absent, after.Status);
    }

    [Fact]
    public void Overtime_is_counted_when_the_policy_allows_it()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(19, 0))
        });

        Assert.Equal(120, result.OvertimeMinutes);
        Assert.Contains(result.Notes, n => n.Contains("overtime"));
    }

    [Fact]
    public void Overtime_needs_approval_when_the_policy_says_so()
    {
        var policy = TestData.Policy();
        policy.RequiresOvertimeApproval = true;

        var result = TestData.Calculate(
            policy: policy,
            logs: new List<AttendanceLog>
            {
                TestData.Punch(TestData.At(9, 0)),
                TestData.Punch(TestData.At(19, 0))
            });

        Assert.Equal(0, result.OvertimeMinutes);
        Assert.Contains(result.Exceptions, e => e.Type == AttendanceExceptionType.UnapprovedOvertime);
    }

    [Fact]
    public void Fifteen_minutes_over_the_shift_is_not_overtime()
    {
        var result = TestData.Calculate(logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(17, 15))
        });

        Assert.Equal(0, result.OvertimeMinutes);
    }

    [Fact]
    public void The_break_is_deducted_from_worked_time()
    {
        var shift = TestData.DayShift();
        shift.BreakMinutes = 60;

        var result = TestData.Calculate(shift: shift, logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(17, 0))
        });

        Assert.Equal(420, result.WorkedMinutes);
    }

    [Fact]
    public void A_log_outside_the_window_is_ignored()
    {
        var policy = TestData.Policy();
        policy.LogWindowAfterMinutes = 120;

        var result = TestData.Calculate(policy: policy, logs: new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(2, 0)),
            TestData.Punch(TestData.At(9, 0)),
            TestData.Punch(TestData.At(17, 0)),
            TestData.Punch(TestData.At(23, 0))
        });

        Assert.Equal(TestData.At(9, 0), result.CheckIn);
        Assert.Equal(TestData.At(17, 0), result.CheckOut);
    }

    [Fact]
    public void The_context_overload_matches_the_graded_overload()
    {
        var logs = new List<AttendanceLog>
        {
            TestData.Punch(TestData.At(9, 5)),
            TestData.Punch(TestData.At(17, 0))
        };
        var calculator = new AttendanceCalculator();

        var graded = calculator.CalculateDailyAttendance(
            TestData.Employee(), TestData.Monday, TestData.DayShift(), TestData.Policy(),
            logs, new List<LeaveRequest>(), new List<Permission>());

        var viaContext = calculator.CalculateDailyAttendance(new AttendanceDayContext(
            TestData.Employee(), TestData.Monday, TestData.DayShift(), TestData.Policy(),
            logs, new List<LeaveRequest>(), new List<Permission>()));

        Assert.Equal(graded.Status, viaContext.Status);
        Assert.Equal(graded.WorkedMinutes, viaContext.WorkedMinutes);
        Assert.Equal(graded.LateMinutes, viaContext.LateMinutes);
    }

    [Fact]
    public void Null_lists_are_treated_as_empty_rather_than_throwing()
    {
        var calculator = new AttendanceCalculator();
        var result = calculator.CalculateDailyAttendance(
            TestData.Employee(), TestData.Monday, TestData.DayShift(), TestData.Policy(),
            null!, null!, null!);

        Assert.Equal(AttendanceStatus.Absent, result.Status);
    }

    [Fact]
    public void A_null_employee_is_a_programming_error()
    {
        var calculator = new AttendanceCalculator();
        Assert.Throws<ArgumentNullException>(() => calculator.CalculateDailyAttendance(
            null!, TestData.Monday, TestData.DayShift(), TestData.Policy(),
            new List<AttendanceLog>(), new List<LeaveRequest>(), new List<Permission>()));
    }
}
