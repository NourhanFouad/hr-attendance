# HR Attendance & Payroll

An attendance engine for shift-based workplaces: raw device punches go in, a
daily attendance record comes out, exceptions reach a manager, and the month
rolls up into payroll figures.

ASP.NET Core MVC, .NET 8, Clean Architecture, SQL Server. Built as a
demonstration project, not a production system.

![Daily attendance screen](docs/attendance.png)

## What it does

```
raw punches ──► cleaning & de-dup ──► shift window ──► daily calculation
                                                          │
                                              ┌───────────┴───────────┐
                                              ▼                       ▼
                                       attendance record      exception notes
                                                                      │
                                                              manager approval
                                                                      │
                                                                      ▼
                                                        payroll attendance summary
```

1. **Import** punches from an attendance device (CSV-style rows or direct
   `AttendanceLog` records). The same punch arriving twice is harmless.
2. **Resolve the shift** for that employee and day from `EmployeeSchedules`,
   including rotating schedules and night shifts that cross midnight.
3. **Calculate the day** with `AttendanceCalculator`: clean the logs, drop
   duplicates inside the tolerance window, pick the first valid in-punch and
   the last valid out-punch, compute late minutes, early-leave minutes, worked
   minutes and overtime, then classify the day.
4. **Record exceptions** that a human should see: missing punch, duplicate
   punch, late arrival, early leave, absence, half day.
5. **Approve** the exceptions that need a decision. Lateness and early leave
   are recorded facts, so they are accepted automatically; a missing or
   duplicated punch waits for a manager.
6. **Summarise** the period per employee: present, late, half, absent, leave,
   holiday, mission, remote, overtime minutes, payable days, and the pay
   breakdown built from the basic salary.

## The calculation signature

The graded entry point is public and unchanged. `AttendanceCalculator` lives in
the domain layer and has no dependency on EF Core, ASP.NET or SQL Server:

```csharp
public AttendanceResult CalculateDailyAttendance(
    Employee employee,
    DateTime date,
    Shift shift,
    AttendancePolicy policy,
    List<AttendanceLog> logs,
    List<LeaveRequest> leaves,
    List<Permission> permissions)
```

A second overload takes an `AttendanceDayContext` record that bundles the same
seven values plus the resolved schedule, so callers with a context object do not
have to unpack it. It delegates to the seven-argument overload; it does not
replace it. Every test calls the seven-argument form directly.

`AttendanceResult` carries the day's status (`Present`, `Late`, `EarlyLeave`,
`Absent`, `HalfDay`, `PaidLeave`, `UnpaidLeave`, `Holiday`, `Mission`,
`RemoteWork`, `MissingPunch`), the in/out timestamps, worked/late/early/overtime
minutes, whether it needs manager approval, and the list of
`AttendanceExceptionNote`s.

## Layers

| Project | Holds | Depends on |
| --- | --- | --- |
| `HrAttendance.Domain` | Employees, shifts, schedules, policies, logs, leaves, permissions, the calculator, payroll calculation | nothing |
| `HrAttendance.Application` | `IApplicationDbContext`, `AttendanceService`, `PayrollService` — the use cases | Domain |
| `HrAttendance.Infrastructure` | `AppDbContext`, entity configuration, indexes, demo seeder | Application |
| `HrAttendance.Web` | MVC controllers, Razor views, `Program.cs` | Infrastructure |

The domain has no `using Microsoft.*` at all, which is what makes the calculation
testable without a database. The application layer talks to storage through
`IApplicationDbContext`, so the tests swap in EF Core's in-memory provider.

## Tables

`Employees`, `Shifts`, `AttendancePolicies`, `EmployeeSchedules`,
`AttendanceLogs`, `DailyAttendance`, `AttendanceExceptions`, `LeaveRequests`,
`Permissions`, `OvertimeRequests`, `PayrollAttendanceSummary`.

Enums are stored as strings so the database stays readable. `DailyAttendance`
has a unique index on `(EmployeeId, Date)`; `AttendanceLogs` is indexed on
`(EmployeeId, Timestamp)`.

## What is real, and what is not

Real and covered by tests:

- The attendance calculation: log cleaning, duplicate removal, night-shift
  windowing, late/early/overtime maths, half-day and absence classification,
  leave and permission handling. 42 domain tests.
- Payroll summarisation and pay calculation from a salary and a summary.
- The application services: calculate a day, calculate a range, approve an
  exception, import logs. 8 tests against EF Core in-memory.
- The MVC screens: employees list, daily attendance with a per-employee
  calculate action and an approve button, payroll summary with a pay breakdown.
- A demo mode (`HR_DEMO=1`) that seeds three employees, a day shift, a night
  shift, a rotating schedule, a fortnight of generated punches, one approved
  leave and one duplicate punch, then calculates the last fortnight.

Not real, and not claimed:

- **No live SQL Server.** The EF Core model is configured for SQL Server
  (`UseSqlServer`, SQL Server column types, indexes), but no server runs in the
  build environment, so nothing was ever migrated or queried against one. The
  demo runs on EF Core's in-memory provider instead. There are no EF migrations
  in the repo; `dotnet ef migrations add Initial` is the first thing to run
  against a real instance.
- **No device integration.** Punches arrive through `ImportLogs`; nothing talks
  to a ZKTeco or similar reader.
- **No authentication.** Anyone who can reach the app is a manager.
- **No real employee data.** Every name, salary and punch in the demo is
  generated sample data.
- **Payroll is attendance-based only.** It does not model tax, insurance,
  deductions, loans or a payroll run; it produces the attendance summary and a
  gross figure a payroll system would consume.
- Overtime requests are stored and calculated, but there is no approval UI for
  them yet.

## Running it

```bash
dotnet build
dotnet test          # 50 tests: 42 domain, 8 application

cd src/HrAttendance.Web
HR_DEMO=1 dotnet run # http://localhost:5000, in-memory data, seeded on start
```

Without `HR_DEMO=1` the app expects a SQL Server connection string in
`appsettings.json` and will fail at the first query until one is provided.

## Layout

```
src/
  HrAttendance.Domain/          employees, shifts, policies, attendance, payroll
  HrAttendance.Application/     services and the storage abstraction
  HrAttendance.Infrastructure/  EF Core context, configuration, demo seeder
  HrAttendance.Web/             MVC controllers, views, static assets
tests/
  HrAttendance.Domain.Tests/    calculation, payroll, schedule rotation
  HrAttendance.Application.Tests/ service behaviour against in-memory EF
```

## Design notes worth defending

- **Night shifts.** A shift whose end time is before its start time crosses
  midnight. `Shift.StartOn(date)` and `Shift.EndOn(date)` handle that, and the
  log window is built from them, so a 22:00–06:00 punch pair is one day, not two
  missing punches.
- **Duplicates before pairing.** Logs are sorted, then anything within
  `policy.DuplicateToleranceSeconds` of the previously kept log is dropped and
  noted. Pairing first would produce nonsense in/out times from a double tap.
- **Grace is a policy, not a constant.** `GraceMinutesIn` and `GraceMinutesOut`
  come from `AttendancePolicies`, so a department can be stricter without a code
  change. Late minutes are reported net of grace and gross of nothing else.
- **The calculator returns data, it does not save it.** Persistence and the
  approval decision belong to the application service; that is what keeps the
  calculation testable with plain objects.
- **Rotation is resolved before calculation.** `EmployeeSchedule` can hold a
  rotation list and a rotation length in days; the service picks the shift for
  the date and passes a single `Shift` to the calculator.
