using HrAttendance.Application.Attendance;
using HrAttendance.Application.Payroll;
using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Scheduling;
using HrAttendance.Domain.Shifts;
using HrAttendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Application.Tests;

/// <summary>
/// The application layer is exercised against EF Core's in-memory provider, so
/// the orchestration and the persistence shape are tested without a SQL Server.
/// </summary>
public class AttendanceServiceTests
{
    private static readonly DateTime Monday = new(2026, 3, 2);

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static async Task<AppDbContext> SeededContextAsync()
    {
        var db = NewContext();
        var day = new Shift { Id = 1, Name = "Day 09:00-17:00", StartTime = new TimeSpan(9, 0, 0), EndTime = new TimeSpan(17, 0, 0) };
        var night = new Shift { Id = 2, Name = "Night 22:00-06:00", StartTime = new TimeSpan(22, 0, 0), EndTime = new TimeSpan(6, 0, 0) };
        db.Shifts.AddRange(day, night);
        db.AttendancePolicies.Add(new AttendancePolicy { Id = 1, Name = "Default" });
        db.Employees.Add(new Employee
        {
            Id = 1, EmployeeCode = "EMP-001", FullName = "Sara Adel", Department = "Operations",
            DeviceUserId = "1001", BasicSalary = 12000m, HireDate = new DateTime(2024, 1, 1)
        });
        db.EmployeeSchedules.Add(new EmployeeSchedule
        {
            Id = 1, EmployeeId = 1, ShiftId = 1, Shift = day,
            EffectiveFrom = Monday.AddDays(-30), EffectiveTo = Monday.AddDays(30)
        });
        db.AttendanceLogs.AddRange(
            new AttendanceLog { Id = 1, EmployeeId = 1, Timestamp = Monday.AddHours(9) },
            new AttendanceLog { Id = 2, EmployeeId = 1, Timestamp = Monday.AddHours(17) });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task Calculating_a_day_stores_the_result_and_marks_it_approved()
    {
        await using var db = await SeededContextAsync();
        var service = new AttendanceService(db);

        var result = await service.CalculateDayAsync(1, Monday);

        Assert.Equal(AttendanceStatus.Present, result.Status);
        var stored = await db.DailyAttendances.SingleAsync();
        Assert.Equal(480, stored.WorkedMinutes);
        Assert.True(stored.IsApproved);
    }

    [Fact]
    public async Task Recalculating_the_same_day_updates_the_same_row()
    {
        await using var db = await SeededContextAsync();
        var service = new AttendanceService(db);

        await service.CalculateDayAsync(1, Monday);
        await service.CalculateDayAsync(1, Monday);

        Assert.Equal(1, await db.DailyAttendances.CountAsync());
    }

    [Fact]
    public async Task A_missing_punch_day_is_stored_unapproved_with_an_exception()
    {
        await using var db = await SeededContextAsync();
        db.AttendanceLogs.RemoveRange(db.AttendanceLogs);
        await db.SaveChangesAsync();
        db.AttendanceLogs.Add(new AttendanceLog { EmployeeId = 1, Timestamp = Monday.AddHours(9) });
        await db.SaveChangesAsync();

        var service = new AttendanceService(db);
        var result = await service.CalculateDayAsync(1, Monday);

        Assert.Equal(AttendanceStatus.MissingPunch, result.Status);
        var stored = await db.DailyAttendances.SingleAsync();
        Assert.False(stored.IsApproved);
        Assert.Equal(1, await db.AttendanceExceptions.CountAsync());
    }

    [Fact]
    public async Task Approving_a_day_closes_its_exceptions()
    {
        await using var db = await SeededContextAsync();
        db.AttendanceLogs.RemoveRange(db.AttendanceLogs);
        db.AttendanceLogs.Add(new AttendanceLog { EmployeeId = 1, Timestamp = Monday.AddHours(9) });
        await db.SaveChangesAsync();

        var service = new AttendanceService(db);
        await service.CalculateDayAsync(1, Monday);
        await service.ApproveDayAsync(1, Monday, "manager@example.test", "Punch confirmed by phone");

        var stored = await db.DailyAttendances.SingleAsync();
        var exception = await db.AttendanceExceptions.SingleAsync();
        Assert.True(stored.IsApproved);
        Assert.Equal(RequestStatus.Approved, exception.Status);
        Assert.Equal("manager@example.test", exception.DecidedBy);
    }

    [Fact]
    public async Task An_employee_without_a_schedule_is_refused_with_a_clear_message()
    {
        await using var db = await SeededContextAsync();
        db.Employees.Add(new Employee { Id = 2, EmployeeCode = "EMP-002", FullName = "Omar" });
        await db.SaveChangesAsync();

        var service = new AttendanceService(db);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CalculateDayAsync(2, Monday));

        Assert.Contains("no shift", error.Message);
    }

    [Fact]
    public async Task Importing_logs_skips_punches_already_stored()
    {
        await using var db = await SeededContextAsync();
        var service = new AttendanceService(db);

        var imported = await service.ImportLogsAsync(new[]
        {
            new AttendanceLog { EmployeeId = 1, Timestamp = Monday.AddHours(9) },
            new AttendanceLog { EmployeeId = 1, Timestamp = Monday.AddHours(13) }
        });

        Assert.Equal(1, imported);
        Assert.Equal(3, await db.AttendanceLogs.CountAsync());
    }

    [Fact]
    public async Task Payroll_summarises_stored_days_and_computes_pay()
    {
        await using var db = await SeededContextAsync();
        var attendance = new AttendanceService(db);
        await attendance.CalculateDayAsync(1, Monday);

        var payroll = new PayrollService(db);
        var summary = await payroll.BuildSummaryAsync(1, Monday, Monday);
        var pay = await payroll.CalculatePayAsync(1, Monday, Monday);

        Assert.Equal(1, summary.PresentDays);
        Assert.Equal(1m, summary.PayableDays);
        Assert.True(pay.TotalPay > 0);
    }

    [Fact]
    public async Task Payroll_refuses_a_period_with_no_calculated_days()
    {
        await using var db = await SeededContextAsync();
        var payroll = new PayrollService(db);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => payroll.BuildSummaryAsync(1, Monday, Monday.AddDays(5)));

        Assert.Contains("Calculate attendance", error.Message);
    }
}
