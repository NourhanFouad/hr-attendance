using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Scheduling;
using HrAttendance.Domain.Shifts;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Infrastructure.Persistence;

/// <summary>
/// Sample data for the demo: three employees, a day shift and a night shift, a
/// rotating schedule, a fortnight of device punches and a few approved leaves.
/// The punches are generated, not a real company's.
/// </summary>
public static class DemoSeeder
{
    public static async Task SeedAsync(AppDbContext db, DateTime? today = null,
        CancellationToken cancellationToken = default)
    {
        if (await db.Employees.AnyAsync(cancellationToken))
        {
            return;
        }

        var anchor = (today ?? DateTime.Today).Date;

        var day = new Shift
        {
            Name = "Day 09:00-17:00",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            BreakMinutes = 0
        };
        var night = new Shift
        {
            Name = "Night 22:00-06:00",
            StartTime = new TimeSpan(22, 0, 0),
            EndTime = new TimeSpan(6, 0, 0)
        };
        db.Shifts.AddRange(day, night);

        db.AttendancePolicies.Add(new AttendancePolicy
        {
            Name = "Default",
            GraceMinutesIn = 10,
            GraceMinutesOut = 5,
            HalfDayThresholdMinutes = 240,
            MinimumPresenceMinutes = 60,
            OvertimeAfterMinutes = 30
        });

        var employees = new[]
        {
            new Employee { EmployeeCode = "EMP-001", FullName = "Sara Adel", Department = "Operations", DeviceUserId = "1001", BasicSalary = 12000m, HireDate = anchor.AddYears(-2) },
            new Employee { EmployeeCode = "EMP-002", FullName = "Omar Hassan", Department = "Sales", DeviceUserId = "1002", BasicSalary = 9500m, HireDate = anchor.AddYears(-1) },
            new Employee { EmployeeCode = "EMP-003", FullName = "Mona Farid", Department = "Support", DeviceUserId = "1003", BasicSalary = 8000m, HireDate = anchor.AddMonths(-8) }
        };
        db.Employees.AddRange(employees);
        await db.SaveChangesAsync(cancellationToken);

        db.EmployeeSchedules.AddRange(
            new EmployeeSchedule
            {
                EmployeeId = employees[0].Id, ShiftId = day.Id, Shift = day,
                EffectiveFrom = anchor.AddDays(-30), EffectiveTo = anchor.AddDays(30)
            },
            new EmployeeSchedule
            {
                EmployeeId = employees[1].Id, ShiftId = day.Id, Shift = day,
                EffectiveFrom = anchor.AddDays(-30), EffectiveTo = anchor.AddDays(30)
            },
            new EmployeeSchedule
            {
                EmployeeId = employees[2].Id, ShiftId = night.Id, Shift = night,
                EffectiveFrom = anchor.AddDays(-30), EffectiveTo = anchor.AddDays(30),
                RotationDays = 7,
                Rotation = new List<Shift> { night, day }
            });

        var random = new Random(7);
        for (var back = 13; back >= 0; back--)
        {
            var date = anchor.AddDays(-back);
            if (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
            {
                continue;
            }

            foreach (var employee in employees)
            {
                if (employee.EmployeeCode == "EMP-003")
                {
                    // The night-shift employee punches at 22:00 and leaves at 06:00 next day.
                    db.AttendanceLogs.Add(new AttendanceLog
                    {
                        EmployeeId = employee.Id, Timestamp = date.AddHours(22).AddMinutes(random.Next(-4, 20)),
                        DeviceId = "DEV-2"
                    });
                    db.AttendanceLogs.Add(new AttendanceLog
                    {
                        EmployeeId = employee.Id, Timestamp = date.AddDays(1).AddHours(6).AddMinutes(random.Next(-10, 25)),
                        DeviceId = "DEV-2"
                    });
                    continue;
                }

                var inAt = date.AddHours(9).AddMinutes(random.Next(-5, 35));
                var outAt = date.AddHours(17).AddMinutes(random.Next(-20, 70));
                db.AttendanceLogs.Add(new AttendanceLog { EmployeeId = employee.Id, Timestamp = inAt, DeviceId = "DEV-1" });
                db.AttendanceLogs.Add(new AttendanceLog { EmployeeId = employee.Id, Timestamp = outAt, DeviceId = "DEV-1" });

                if (back == 0 && employee.EmployeeCode == "EMP-002")
                {
                    // A double tap on the reader leaves a duplicate punch, which the
                    // calculation flags and a manager has to clear.
                    db.AttendanceLogs.Add(new AttendanceLog
                    {
                        EmployeeId = employee.Id, Timestamp = inAt.AddSeconds(20), DeviceId = "DEV-1"
                    });
                }
            }
        }

        db.LeaveRequests.Add(new LeaveRequest
        {
            EmployeeId = employees[1].Id,
            Type = LeaveType.Annual,
            FromDate = anchor.AddDays(-3),
            ToDate = anchor.AddDays(-3),
            Status = RequestStatus.Approved,
            Reason = "Family event"
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
