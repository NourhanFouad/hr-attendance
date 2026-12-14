using HrAttendance.Application.Abstractions;
using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Scheduling;
using HrAttendance.Domain.Shifts;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Application.Attendance;

public interface IAttendanceService
{
    /// <summary>Calculates and stores one employee-day.</summary>
    Task<AttendanceResult> CalculateDayAsync(int employeeId, DateTime date, CancellationToken cancellationToken = default);

    /// <summary>Calculates a range of days for one employee, for example a payroll period.</summary>
    Task<IReadOnlyList<AttendanceResult>> CalculateRangeAsync(int employeeId, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    /// <summary>A manager approves a day that needed attention.</summary>
    Task ApproveDayAsync(int employeeId, DateTime date, string manager, string note, CancellationToken cancellationToken = default);

    /// <summary>Imports raw device punches, dropping duplicates that already exist.</summary>
    Task<int> ImportLogsAsync(IEnumerable<AttendanceLog> logs, CancellationToken cancellationToken = default);
}

/// <summary>
/// Orchestration around the domain calculator: find the schedule, resolve the
/// shift, gather the day's inputs, call the one calculation, then persist the
/// result and the exceptions it raised.
/// </summary>
public sealed class AttendanceService : IAttendanceService
{
    private readonly IApplicationDbContext _db;
    private readonly AttendanceCalculator _calculator;

    public AttendanceService(IApplicationDbContext db, AttendanceCalculator? calculator = null)
    {
        _db = db;
        _calculator = calculator ?? new AttendanceCalculator();
    }

    public async Task<AttendanceResult> CalculateDayAsync(int employeeId, DateTime date,
        CancellationToken cancellationToken = default)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
                       ?? throw new InvalidOperationException($"Employee {employeeId} was not found.");

        var schedule = await _db.EmployeeSchedules
            .Include(s => s.Shift)
            .Where(s => s.EmployeeId == employeeId && s.EffectiveFrom <= date.Date &&
                        (s.EffectiveTo == null || s.EffectiveTo >= date.Date))
            .OrderByDescending(s => s.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (schedule?.Shift is null)
        {
            throw new InvalidOperationException(
                $"Employee {employee.EmployeeCode} has no shift on {date:yyyy-MM-dd}.");
        }

        var policy = await _db.AttendancePolicies.OrderBy(p => p.Id).FirstOrDefaultAsync(cancellationToken)
                     ?? new AttendancePolicy();

        var logs = await _db.AttendanceLogs
            .Where(l => l.EmployeeId == employeeId && l.Timestamp >= date.Date.AddDays(-1)
                        && l.Timestamp < date.Date.AddDays(2))
            .ToListAsync(cancellationToken);

        var leaves = await _db.LeaveRequests
            .Where(l => l.EmployeeId == employeeId && l.FromDate <= date.Date && l.ToDate >= date.Date)
            .ToListAsync(cancellationToken);

        var permissions = await _db.Permissions
            .Where(p => p.EmployeeId == employeeId && p.Date == date.Date)
            .ToListAsync(cancellationToken);

        var result = _calculator.CalculateDailyAttendance(
            employee, date, schedule.ShiftFor(date) ?? schedule.Shift, policy, logs, leaves, permissions);

        await StoreAsync(result, cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<AttendanceResult>> CalculateRangeAsync(int employeeId, DateTime from,
        DateTime to, CancellationToken cancellationToken = default)
    {
        var results = new List<AttendanceResult>();
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            results.Add(await CalculateDayAsync(employeeId, day, cancellationToken));
        }

        return results;
    }

    public async Task ApproveDayAsync(int employeeId, DateTime date, string manager, string note,
        CancellationToken cancellationToken = default)
    {
        var day = await _db.DailyAttendances
            .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.Date == date.Date, cancellationToken)
            ?? throw new InvalidOperationException("That day has not been calculated yet.");

        day.IsApproved = true;
        day.ApprovedBy = manager;
        day.ApprovedAt = DateTime.UtcNow;

        var open = await _db.AttendanceExceptions
            .Where(e => e.EmployeeId == employeeId && e.Date == date.Date && e.Status == RequestStatus.Pending)
            .ToListAsync(cancellationToken);

        foreach (var exception in open)
        {
            exception.Status = RequestStatus.Approved;
            exception.DecidedBy = manager;
            exception.DecidedAt = DateTime.UtcNow;
            exception.DecisionNote = note;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> ImportLogsAsync(IEnumerable<AttendanceLog> logs,
        CancellationToken cancellationToken = default)
    {
        var imported = 0;
        foreach (var log in logs)
        {
            var exists = await _db.AttendanceLogs.AnyAsync(
                l => l.EmployeeId == log.EmployeeId && l.Timestamp == log.Timestamp, cancellationToken);
            if (exists)
            {
                continue;
            }

            _db.AttendanceLogs.Add(log);
            imported++;
        }

        if (imported > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return imported;
    }

    private async Task StoreAsync(AttendanceResult result, CancellationToken cancellationToken)
    {
        var day = await _db.DailyAttendances.FirstOrDefaultAsync(
            d => d.EmployeeId == result.EmployeeId && d.Date == result.Date, cancellationToken);

        if (day is null)
        {
            day = new DailyAttendance { EmployeeId = result.EmployeeId, Date = result.Date };
            _db.DailyAttendances.Add(day);
        }

        day.Apply(result);
        day.IsApproved = !result.NeedsManagerApproval;

        foreach (var note in result.Exceptions)
        {
            var already = await _db.AttendanceExceptions.AnyAsync(
                e => e.EmployeeId == result.EmployeeId && e.Date == result.Date && e.Type == note.Type,
                cancellationToken);
            if (already)
            {
                continue;
            }

            var exception = AttendanceException.FromNote(result.EmployeeId, result.Date, note);

            // Lateness and early leave are recorded facts, not open questions. Only
            // the types that need a human (missing punch, duplicates, manual edits)
            // start as pending.
            if (!result.NeedsManagerApproval)
            {
                exception.Status = RequestStatus.Approved;
                exception.DecidedBy = "system";
                exception.DecidedAt = DateTime.UtcNow;
                exception.DecisionNote = "Recorded automatically; no manager action needed.";
            }

            _db.AttendanceExceptions.Add(exception);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
