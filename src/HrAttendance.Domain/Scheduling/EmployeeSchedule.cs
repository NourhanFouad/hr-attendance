using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Shifts;

namespace HrAttendance.Domain.Scheduling;

/// <summary>
/// An employee's shift assignment for a period. When the period carries a
/// rotation, the shift for a given day comes from the rotation cycle rather than
/// from <see cref="ShiftId"/>.
/// </summary>
public class EmployeeSchedule
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int ShiftId { get; set; }
    public Shift? Shift { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Days per rotation step, for example 7 for weekly rotation.</summary>
    public int? RotationDays { get; set; }

    /// <summary>The shifts in rotation order; empty for a fixed shift.</summary>
    public List<Shift> Rotation { get; set; } = new();

    public bool Covers(DateTime date) =>
        date.Date >= EffectiveFrom.Date && (EffectiveTo is null || date.Date <= EffectiveTo.Value.Date);

    /// <summary>
    /// The shift for a date: the rotation entry when there is a rotation,
    /// otherwise the fixed shift.
    /// </summary>
    public Shift? ShiftFor(DateTime date)
    {
        if (!Covers(date))
        {
            return null;
        }

        if (Rotation.Count == 0 || RotationDays is null or <= 0)
        {
            return Shift;
        }

        var days = (date.Date - EffectiveFrom.Date).Days;
        var step = days / RotationDays.Value;
        return Rotation[step % Rotation.Count];
    }
}
