using HrAttendance.Application.Abstractions;
using HrAttendance.Infrastructure;
using HrAttendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// The demo flag swaps SQL Server for EF Core's in-memory provider so the app can
// be run and clicked through without a database server. Nothing else changes:
// the same DbContext, the same model, the same services.
var demo = builder.Configuration.GetValue<bool>("Demo") ||
           Environment.GetEnvironmentVariable("HR_DEMO") == "1";
if (demo)
{
    builder.Services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase("hr-demo"));
    builder.Services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<AppDbContext>());
    builder.Services.AddSingleton<HrAttendance.Domain.Attendance.AttendanceCalculator>();
    builder.Services.AddScoped<HrAttendance.Application.Attendance.IAttendanceService,
        HrAttendance.Application.Attendance.AttendanceService>();
    builder.Services.AddScoped<HrAttendance.Application.Payroll.IPayrollService,
        HrAttendance.Application.Payroll.PayrollService>();
}
else
{
    builder.Services.AddInfrastructure(builder.Configuration);
}

var app = builder.Build();

if (demo || args.Contains("seed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DemoSeeder.SeedAsync(db);

    // In the demo the last two weeks are calculated straight away so the screens
    // have something real to show. Production runs this from a nightly job.
    if (demo)
    {
        var attendance = scope.ServiceProvider
            .GetRequiredService<HrAttendance.Application.Attendance.IAttendanceService>();
        foreach (var employee in db.Employees.ToList())
        {
            await attendance.CalculateRangeAsync(employee.Id, DateTime.Today.AddDays(-13), DateTime.Today);
        }
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Employees}/{action=Index}/{id?}");

app.Run();

/// <summary>Marker so the integration tests can host the real pipeline.</summary>
public partial class Program
{
}
