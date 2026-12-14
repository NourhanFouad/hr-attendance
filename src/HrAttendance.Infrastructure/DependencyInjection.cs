using HrAttendance.Application.Abstractions;
using HrAttendance.Application.Attendance;
using HrAttendance.Application.Payroll;
using HrAttendance.Domain.Attendance;
using HrAttendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HrAttendance.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Wires the SQL Server context and the application services.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
                               ?? "Server=(localdb)\\MSSQLLocalDB;Database=HrAttendance;Trusted_Connection=True;";

        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddSingleton<AttendanceCalculator>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IPayrollService, PayrollService>();
        return services;
    }
}
