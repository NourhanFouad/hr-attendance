using HrAttendance.Application.Abstractions;
using HrAttendance.Application.Payroll;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Web.Controllers;

public class PayrollController : Controller
{
    private readonly IPayrollService _payroll;
    private readonly IApplicationDbContext _db;

    public PayrollController(IPayrollService payroll, IApplicationDbContext db)
    {
        _payroll = payroll;
        _db = db;
    }

    public async Task<IActionResult> Index(int? employeeId, DateTime? from, DateTime? to,
        CancellationToken cancellationToken)
    {
        var start = (from ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
        var end = (to ?? start.AddMonths(1).AddDays(-1)).Date;

        ViewBag.From = start;
        ViewBag.To = end;
        ViewBag.Employees = await _db.Employees.OrderBy(e => e.EmployeeCode).ToListAsync(cancellationToken);

        if (employeeId is null)
        {
            return View(null);
        }

        try
        {
            var summary = await _payroll.BuildSummaryAsync(employeeId.Value, start, end, cancellationToken);
            var pay = await _payroll.CalculatePayAsync(employeeId.Value, start, end,
                cancellationToken: cancellationToken);
            ViewBag.Pay = pay;
            return View(summary);
        }
        catch (InvalidOperationException error)
        {
            ViewBag.Error = error.Message;
            return View(null);
        }
    }
}
