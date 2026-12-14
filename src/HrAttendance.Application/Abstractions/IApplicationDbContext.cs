using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Payroll;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Scheduling;
using HrAttendance.Domain.Shifts;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Application.Abstractions;

/// <summary>
/// What the application layer needs from storage. Infrastructure implements it
/// with EF Core; the tests implement it in memory, so business rules are tested
/// without a database server.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Employee> Employees { get; }
    DbSet<Shift> Shifts { get; }
    DbSet<AttendancePolicy> AttendancePolicies { get; }
    DbSet<EmployeeSchedule> EmployeeSchedules { get; }
    DbSet<AttendanceLog> AttendanceLogs { get; }
    DbSet<DailyAttendance> DailyAttendances { get; }
    DbSet<AttendanceException> AttendanceExceptions { get; }
    DbSet<LeaveRequest> LeaveRequests { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<OvertimeRequest> OvertimeRequests { get; }
    DbSet<PayrollAttendanceSummary> PayrollSummaries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
