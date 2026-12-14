using HrAttendance.Application.Abstractions;
using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Payroll;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Application.Payroll;

public interface IPayrollService
{
    Task<PayrollAttendanceSummary> BuildSummaryAsync(int employeeId, DateTime periodStart, DateTime periodEnd,
        CancellationToken cancellationToken = default);

    Task<PayrollAmount> CalculatePayAsync(int employeeId, DateTime periodStart, DateTime periodEnd,
        decimal overtimeMultiplier = 1.5m, decimal lateDeductionPerMinute = 0m,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Payroll reads decided days only. If a day still has an open exception it is
/// counted and reported, never quietly paid or quietly dropped.
/// </summary>
public sealed class PayrollService : IPayrollService
{
    private readonly IApplicationDbContext _db;

    public PayrollService(IApplicationDbContext db) => _db = db;

    public async Task<PayrollAttendanceSummary> BuildSummaryAsync(int employeeId, DateTime periodStart,
        DateTime periodEnd, CancellationToken cancellationToken = default)
    {
        var days = await _db.DailyAttendances
            .Where(d => d.EmployeeId == employeeId && d.Date >= periodStart.Date && d.Date <= periodEnd.Date)
            .OrderBy(d => d.Date)
            .ToListAsync(cancellationToken);

        if (days.Count == 0)
        {
            throw new InvalidOperationException(
                "No calculated days in that period. Calculate attendance before running payroll.");
        }

        var openExceptions = await _db.AttendanceExceptions.CountAsync(
            e => e.EmployeeId == employeeId && e.Date >= periodStart.Date && e.Date <= periodEnd.Date
                 && e.Status == RequestStatus.Pending, cancellationToken);

        var summary = PayrollCalculator.Summarise(employeeId, periodStart, periodEnd, days, openExceptions);

        var stored = await _db.PayrollSummaries.FirstOrDefaultAsync(
            s => s.EmployeeId == employeeId && s.PeriodStart == periodStart.Date
                 && s.PeriodEnd == periodEnd.Date, cancellationToken);

        if (stored is null)
        {
            stored = new PayrollAttendanceSummary
            {
                EmployeeId = employeeId,
                PeriodStart = periodStart.Date,
                PeriodEnd = periodEnd.Date
            };
            _db.PayrollSummaries.Add(stored);
        }

        stored.PresentDays = summary.PresentDays;
        stored.LateDays = summary.LateDays;
        stored.HalfDays = summary.HalfDays;
        stored.AbsentDays = summary.AbsentDays;
        stored.PaidLeaveDays = summary.PaidLeaveDays;
        stored.UnpaidLeaveDays = summary.UnpaidLeaveDays;
        stored.HolidayDays = summary.HolidayDays;
        stored.MissionDays = summary.MissionDays;
        stored.RemoteDays = summary.RemoteDays;
        stored.MissingPunchDays = summary.MissingPunchDays;
        stored.TotalLateMinutes = summary.TotalLateMinutes;
        stored.TotalOvertimeMinutes = summary.TotalOvertimeMinutes;
        stored.UnresolvedExceptions = openExceptions;
        stored.GeneratedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    public async Task<PayrollAmount> CalculatePayAsync(int employeeId, DateTime periodStart, DateTime periodEnd,
        decimal overtimeMultiplier = 1.5m, decimal lateDeductionPerMinute = 0m,
        CancellationToken cancellationToken = default)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
                       ?? throw new InvalidOperationException($"Employee {employeeId} was not found.");

        var summary = await BuildSummaryAsync(employeeId, periodStart, periodEnd, cancellationToken);
        var periodDays = (periodEnd.Date - periodStart.Date).Days + 1;

        return PayrollCalculator.CalculatePay(employee.BasicSalary, summary, periodDays,
            overtimeMultiplier, lateDeductionPerMinute);
    }
}
