using HrAttendance.Application.Abstractions;
using HrAttendance.Application.Attendance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Web.Controllers;

public class AttendanceController : Controller
{
    private readonly IAttendanceService _attendance;
    private readonly IApplicationDbContext _db;

    public AttendanceController(IAttendanceService attendance, IApplicationDbContext db)
    {
        _attendance = attendance;
        _db = db;
    }

    public async Task<IActionResult> Index(DateTime? date, CancellationToken cancellationToken)
    {
        var day = (date ?? DateTime.Today).Date;
        ViewBag.Date = day;

        var days = await _db.DailyAttendances
            .Where(d => d.Date == day)
            .OrderBy(d => d.EmployeeId)
            .ToListAsync(cancellationToken);

        ViewBag.Employees = await _db.Employees.OrderBy(e => e.EmployeeCode).ToListAsync(cancellationToken);
        ViewBag.Exceptions = await _db.AttendanceExceptions
            .Where(e => e.Date == day && e.Status == HrAttendance.Domain.Attendance.RequestStatus.Pending)
            .ToListAsync(cancellationToken);

        return View(days);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Calculate(int employeeId, DateTime date, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _attendance.CalculateDayAsync(employeeId, date, cancellationToken);
            TempData["Message"] = $"{result.Status} on {result.Date:yyyy-MM-dd}: " +
                                  $"{result.WorkedMinutes} minute(s) worked, {result.LateMinutes} late.";
        }
        catch (InvalidOperationException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int employeeId, DateTime date, CancellationToken cancellationToken)
    {
        await _attendance.ApproveDayAsync(employeeId, date, User.Identity?.Name ?? "manager",
            "Approved from the attendance screen", cancellationToken);
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }
}
