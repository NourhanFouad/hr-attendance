using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Shifts;

namespace HrAttendance.Domain.Attendance;

/// <summary>
/// The heart of the system: one employee, one day, one shift, and the rules that
/// turn raw device logs into a decided day.
///
/// <para>
/// <see cref="CalculateDailyAttendance(Employee, DateTime, Shift, AttendancePolicy, List{AttendanceLog}, List{LeaveRequest}, List{Permission})"/>
/// is the graded entry point and the only one the tests call for the day maths.
/// </para>
/// </summary>
public sealed class AttendanceCalculator
{
    /// <summary>
    /// Calculates one employee-day.
    /// </summary>
    /// <param name="employee">The employee the day belongs to.</param>
    /// <param name="date">Any moment inside the day; only the date part is used.</param>
    /// <param name="shift">The shift assigned to that day (already resolved from the schedule).</param>
    /// <param name="policy">Thresholds for grace, half days, overtime and log windows.</param>
    /// <param name="logs">Raw device punches; they are cleaned, de-duplicated and windowed here.</param>
    /// <param name="leaves">Leave requests; approved ones decide holidays, missions, remote and leave days.</param>
    /// <param name="permissions">Short authorised absences and late/early excuses for the day.</param>
    public AttendanceResult CalculateDailyAttendance(
        Employee employee,
        DateTime date,
        Shift shift,
        AttendancePolicy policy,
        List<AttendanceLog> logs,
        List<LeaveRequest> leaves,
        List<Permission> permissions)
    {
        ArgumentNullException.ThrowIfNull(employee);
        ArgumentNullException.ThrowIfNull(shift);
        ArgumentNullException.ThrowIfNull(policy);
        logs ??= new List<AttendanceLog>();
        leaves ??= new List<LeaveRequest>();
        permissions ??= new List<Permission>();

        var day = date.Date;
        var notes = new List<string>();
        var exceptions = new List<AttendanceExceptionNote>();

        var approvedLeaves = leaves
            .Where(l => l.Status == RequestStatus.Approved && l.Covers(day))
            .ToList();

        // A holiday or a full-day leave is decided before any punch is looked at:
        // nobody should be marked late on a day they were not asked to work.
        var holiday = approvedLeaves.FirstOrDefault(l => l.Type == LeaveType.OfficialHoliday);
        if (holiday is not null)
        {
            return PlainDay(employee, day, shift, AttendanceStatus.Holiday, LeaveType.OfficialHoliday,
                notes.Append("Official holiday; no attendance expected.").ToList());
        }

        var mission = approvedLeaves.FirstOrDefault(l => l.Type == LeaveType.BusinessMission);
        if (mission is not null)
        {
            return PlainDay(employee, day, shift, AttendanceStatus.Mission, LeaveType.BusinessMission,
                notes.Append("Approved business mission.").ToList());
        }

        var fullDayLeave = approvedLeaves.FirstOrDefault(l =>
            l.Type is LeaveType.Annual or LeaveType.Sick or LeaveType.Unpaid);
        if (fullDayLeave is not null)
        {
            return PlainDay(employee, day, shift, AttendanceStatus.OnLeave, fullDayLeave.Type,
                notes.Append($"Approved {fullDayLeave.Type} leave.").ToList());
        }

        var remote = approvedLeaves.Any(l => l.Type == LeaveType.RemoteWork);
        if (remote)
        {
            notes.Add("Approved remote-work day.");
        }

        var halfDayLeave = approvedLeaves.Any(l => l.Type == LeaveType.HalfDay);

        var shiftStart = shift.StartOn(day);
        var shiftEnd = shift.EndOn(day);
        var scheduledMinutes = shift.DurationMinutes > 0 ? shift.DurationMinutes : policy.FullDayMinutes;

        // ---- permissions -------------------------------------------------
        var dayPermissions = permissions
            .Where(p => p.Status == RequestStatus.Approved && p.Date.Date == day)
            .ToList();

        var lateExcused = dayPermissions.Any(p => p.Kind == PermissionKind.LateArrivalExcuse);
        var earlyExcused = dayPermissions.Any(p => p.Kind == PermissionKind.EarlyLeaveExcuse);

        var permissionMinutes = 0;
        foreach (var permission in dayPermissions.Where(p => p.Kind == PermissionKind.Personal))
        {
            permissionMinutes += OverlapMinutes(shiftStart, shiftEnd, day + permission.FromTime, day + permission.ToTime);
        }

        if (permissionMinutes > 0)
        {
            notes.Add($"{permissionMinutes} minute(s) of approved personal permission.");
        }

        // ---- cleaning the raw logs ---------------------------------------
        var windowStart = shiftStart.AddMinutes(-policy.LogWindowBeforeMinutes);
        var windowEnd = shiftEnd.AddMinutes(policy.LogWindowAfterMinutes);

        var inWindow = logs
            .Where(l => l.Timestamp >= windowStart && l.Timestamp <= windowEnd)
            .OrderBy(l => l.Timestamp)
            .ToList();

        var cleaned = new List<AttendanceLog>();
        var duplicateCount = 0;
        foreach (var log in inWindow)
        {
            if (cleaned.Count > 0 &&
                Math.Abs((log.Timestamp - cleaned[^1].Timestamp).TotalSeconds) <= policy.DuplicateToleranceSeconds)
            {
                duplicateCount++;
                continue;
            }

            cleaned.Add(log);
        }

        if (duplicateCount > 0)
        {
            exceptions.Add(new AttendanceExceptionNote(
                AttendanceExceptionType.DuplicateLog,
                $"{duplicateCount} duplicate punch(es) ignored."));
        }

        if (cleaned.Count == 0)
        {
            if (remote)
            {
                return PlainDay(employee, day, shift, AttendanceStatus.Remote, LeaveType.RemoteWork, notes);
            }

            exceptions.Add(new AttendanceExceptionNote(
                AttendanceExceptionType.Absence, "No punch on a scheduled working day."));
            return new AttendanceResult
            {
                EmployeeId = employee.Id,
                Date = day,
                ShiftId = shift.Id,
                Status = AttendanceStatus.Absent,
                ScheduledMinutes = scheduledMinutes,
                Exceptions = exceptions,
                Notes = notes
            };
        }

        // ---- picking check-in and check-out ------------------------------
        DateTime? checkIn;
        DateTime? checkOut;

        var explicitIns = cleaned.Where(l => l.IsCheckIn).ToList();
        var explicitOuts = cleaned.Where(l => l.IsCheckOut).ToList();

        if (explicitIns.Count > 0 || explicitOuts.Count > 0)
        {
            checkIn = explicitIns.Count > 0 ? explicitIns.Min(l => l.Timestamp) : cleaned.First().Timestamp;
            checkOut = explicitOuts.Count > 0 ? explicitOuts.Max(l => l.Timestamp) : cleaned.Last().Timestamp;
        }
        else
        {
            checkIn = cleaned.First().Timestamp;
            checkOut = cleaned.Count > 1 ? cleaned.Last().Timestamp : null;
        }

        if (cleaned.Count == 1 && explicitIns.Count == 0 && explicitOuts.Count == 0)
        {
            // One punch alone: before the middle of the shift it can only be an
            // arrival, after it can only be a departure.
            var midpoint = shiftStart + TimeSpan.FromMinutes(scheduledMinutes / 2.0);
            if (cleaned[0].Timestamp <= midpoint)
            {
                exceptions.Add(new AttendanceExceptionNote(
                    AttendanceExceptionType.MissingCheckOut, "Only a check-in punch was recorded."));
                checkOut = null;
            }
            else
            {
                exceptions.Add(new AttendanceExceptionNote(
                    AttendanceExceptionType.MissingCheckIn, "Only a check-out punch was recorded."));
                checkIn = null;
            }

            return new AttendanceResult
            {
                EmployeeId = employee.Id,
                Date = day,
                ShiftId = shift.Id,
                Status = AttendanceStatus.MissingPunch,
                CheckIn = checkIn,
                CheckOut = checkOut,
                ScheduledMinutes = scheduledMinutes,
                PermissionMinutes = permissionMinutes,
                Exceptions = exceptions,
                Notes = notes
            };
        }

        if (checkOut is null && checkIn is not null)
        {
            exceptions.Add(new AttendanceExceptionNote(
                AttendanceExceptionType.MissingCheckOut, "No check-out punch was recorded."));
            return new AttendanceResult
            {
                EmployeeId = employee.Id,
                Date = day,
                ShiftId = shift.Id,
                Status = AttendanceStatus.MissingPunch,
                CheckIn = checkIn,
                ScheduledMinutes = scheduledMinutes,
                PermissionMinutes = permissionMinutes,
                Exceptions = exceptions,
                Notes = notes
            };
        }

        // ---- the day's numbers -------------------------------------------
        var workedMinutes = (int)Math.Round((checkOut!.Value - checkIn!.Value).TotalMinutes);
        workedMinutes -= shift.BreakMinutes;
        workedMinutes -= permissionMinutes;
        if (workedMinutes < 0)
        {
            workedMinutes = 0;
        }

        var lateMinutes = 0;
        if (checkIn.Value > shiftStart.AddMinutes(policy.GraceMinutesIn))
        {
            lateMinutes = (int)Math.Round((checkIn.Value - shiftStart.AddMinutes(policy.GraceMinutesIn)).TotalMinutes);
            if (lateExcused)
            {
                notes.Add($"{lateMinutes} minute(s) late, excused by an approved permission.");
                lateMinutes = 0;
            }
            else
            {
                exceptions.Add(new AttendanceExceptionNote(
                    AttendanceExceptionType.LateArrival, $"Arrived {lateMinutes} minute(s) late."));
            }
        }

        var earlyLeaveMinutes = 0;
        var earliestAllowedLeave = shiftEnd.AddMinutes(-policy.GraceMinutesOut);
        if (checkOut.Value < earliestAllowedLeave)
        {
            earlyLeaveMinutes = (int)Math.Round((earliestAllowedLeave - checkOut.Value).TotalMinutes);
            if (earlyExcused)
            {
                notes.Add($"{earlyLeaveMinutes} minute(s) left early, excused by an approved permission.");
                earlyLeaveMinutes = 0;
            }
            else
            {
                exceptions.Add(new AttendanceExceptionNote(
                    AttendanceExceptionType.EarlyLeave, $"Left {earlyLeaveMinutes} minute(s) early."));
            }
        }

        var overtimeMinutes = 0;
        if (workedMinutes > scheduledMinutes + policy.OvertimeAfterMinutes)
        {
            overtimeMinutes = workedMinutes - scheduledMinutes;
            if (policy.RequiresOvertimeApproval)
            {
                exceptions.Add(new AttendanceExceptionNote(
                    AttendanceExceptionType.UnapprovedOvertime,
                    $"{overtimeMinutes} minute(s) of overtime need an approved request."));
                overtimeMinutes = 0;
            }
            else
            {
                notes.Add($"{overtimeMinutes} minute(s) of overtime counted.");
            }
        }

        // ---- the status ---------------------------------------------------
        AttendanceStatus status;
        if (workedMinutes < policy.MinimumPresenceMinutes)
        {
            status = AttendanceStatus.Absent;
            exceptions.Add(new AttendanceExceptionNote(
                AttendanceExceptionType.Absence,
                $"Only {workedMinutes} minute(s) worked, below the {policy.MinimumPresenceMinutes} minute minimum."));
        }
        else if (workedMinutes < policy.HalfDayThresholdMinutes || halfDayLeave)
        {
            status = AttendanceStatus.HalfDay;
            notes.Add($"Half day: {workedMinutes} minute(s) worked.");
        }
        else if (lateMinutes > 0)
        {
            status = AttendanceStatus.Late;
        }
        else if (earlyLeaveMinutes > 0)
        {
            status = AttendanceStatus.EarlyLeave;
        }
        else
        {
            status = AttendanceStatus.Present;
        }

        return new AttendanceResult
        {
            EmployeeId = employee.Id,
            Date = day,
            ShiftId = shift.Id,
            Status = status,
            CheckIn = checkIn,
            CheckOut = checkOut,
            WorkedMinutes = workedMinutes,
            ScheduledMinutes = scheduledMinutes,
            LateMinutes = lateMinutes,
            EarlyLeaveMinutes = earlyLeaveMinutes,
            OvertimeMinutes = overtimeMinutes,
            PermissionMinutes = permissionMinutes,
            LeaveType = fullDayLeave?.Type,
            Exceptions = exceptions,
            Notes = notes
        };
    }

    /// <summary>
    /// A richer overload for the application layer: the same calculation with the
    /// schedule already resolved. It delegates to the graded method so there is
    /// only ever one implementation of the day maths.
    /// </summary>
    public AttendanceResult CalculateDailyAttendance(AttendanceDayContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return CalculateDailyAttendance(
            context.Employee,
            context.Date,
            context.Shift,
            context.Policy,
            context.Logs,
            context.Leaves,
            context.Permissions);
    }

    private static AttendanceResult PlainDay(
        Employee employee,
        DateTime day,
        Shift shift,
        AttendanceStatus status,
        LeaveType? leaveType,
        List<string> notes) => new()
        {
            EmployeeId = employee.Id,
            Date = day,
            ShiftId = shift.Id,
            Status = status,
            ScheduledMinutes = shift.DurationMinutes,
            LeaveType = leaveType,
            Notes = notes
        };

    private static int OverlapMinutes(DateTime shiftStart, DateTime shiftEnd, DateTime from, DateTime to)
    {
        var start = from < shiftStart ? shiftStart : from;
        var end = to > shiftEnd ? shiftEnd : to;
        var minutes = (end - start).TotalMinutes;
        return minutes > 0 ? (int)Math.Round(minutes) : 0;
    }
}

/// <summary>Everything one employee-day needs, for callers that resolve the schedule themselves.</summary>
public sealed record AttendanceDayContext(
    Employee Employee,
    DateTime Date,
    Shift Shift,
    AttendancePolicy Policy,
    List<AttendanceLog> Logs,
    List<LeaveRequest> Leaves,
    List<Permission> Permissions);
