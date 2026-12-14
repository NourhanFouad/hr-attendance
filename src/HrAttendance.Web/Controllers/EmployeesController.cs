using HrAttendance.Application.Abstractions;
using HrAttendance.Domain.Employees;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Web.Controllers;

public class EmployeesController : Controller
{
    private readonly IApplicationDbContext _db;

    public EmployeesController(IApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var employees = await _db.Employees
            .OrderBy(e => e.EmployeeCode)
            .ToListAsync(cancellationToken);
        return View(employees);
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (employee is null)
        {
            return NotFound();
        }

        ViewBag.Schedule = await _db.EmployeeSchedules
            .Where(s => s.EmployeeId == id)
            .OrderByDescending(s => s.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        ViewBag.RecentDays = await _db.DailyAttendances
            .Where(d => d.EmployeeId == id)
            .OrderByDescending(d => d.Date)
            .Take(14)
            .ToListAsync(cancellationToken);

        return View(employee);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Employee employee, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return RedirectToAction(nameof(Index));
        }

        _db.Employees.Add(employee);
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }
}
