using HrAttendance.Application.Abstractions;
using HrAttendance.Domain.Attendance;
using HrAttendance.Domain.Employees;
using HrAttendance.Domain.Payroll;
using HrAttendance.Domain.Policies;
using HrAttendance.Domain.Scheduling;
using HrAttendance.Domain.Shifts;
using Microsoft.EntityFrameworkCore;

namespace HrAttendance.Infrastructure.Persistence;

/// <summary>
/// The EF Core model, configured for SQL Server. The configurations below are
/// explicit on purpose: the attendance tables carry indexes and precision that
/// belong in the model, not in a migration nobody can read.
/// </summary>
public class AppDbContext : DbContext, IApplicationDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
    public DbSet<EmployeeSchedule> EmployeeSchedules => Set<EmployeeSchedule>();
    public DbSet<AttendanceLog> AttendanceLogs => Set<AttendanceLog>();
    public DbSet<DailyAttendance> DailyAttendances => Set<DailyAttendance>();
    public DbSet<AttendanceException> AttendanceExceptions => Set<AttendanceException>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<OvertimeRequest> OvertimeRequests => Set<OvertimeRequest>();
    public DbSet<PayrollAttendanceSummary> PayrollSummaries => Set<PayrollAttendanceSummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("Employees");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EmployeeCode).HasMaxLength(20).IsRequired();
            entity.HasIndex(e => e.EmployeeCode).IsUnique();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Department).HasMaxLength(100);
            entity.Property(e => e.DeviceUserId).HasMaxLength(40);
            entity.Property(e => e.BasicSalary).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Shift>(entity =>
        {
            entity.ToTable("Shifts");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).HasMaxLength(80).IsRequired();
            entity.Ignore(s => s.CrossesMidnight);
            entity.Ignore(s => s.Duration);
            entity.Ignore(s => s.DurationMinutes);
        });

        modelBuilder.Entity<AttendancePolicy>(entity =>
        {
            entity.ToTable("AttendancePolicies");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<EmployeeSchedule>(entity =>
        {
            entity.ToTable("EmployeeSchedules");
            entity.HasKey(s => s.Id);
            entity.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId);
            entity.HasOne(s => s.Shift).WithMany().HasForeignKey(s => s.ShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Ignore(s => s.Rotation);
            entity.HasIndex(s => new { s.EmployeeId, s.EffectiveFrom });
        });

        modelBuilder.Entity<AttendanceLog>(entity =>
        {
            entity.ToTable("AttendanceLogs");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.DeviceId).HasMaxLength(40);
            entity.Property(l => l.Direction).HasMaxLength(10);
            entity.Ignore(l => l.IsCheckIn);
            entity.Ignore(l => l.IsCheckOut);
            entity.HasIndex(l => new { l.EmployeeId, l.Timestamp }).IsUnique();
        });

        modelBuilder.Entity<DailyAttendance>(entity =>
        {
            entity.ToTable("DailyAttendance");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(d => new { d.EmployeeId, d.Date }).IsUnique();
        });

        modelBuilder.Entity<AttendanceException>(entity =>
        {
            entity.ToTable("AttendanceExceptions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Type).HasConversion<string>().HasMaxLength(30);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Description).HasMaxLength(400);
            entity.HasIndex(e => new { e.EmployeeId, e.Date, e.Status });
        });

        modelBuilder.Entity<LeaveRequest>(entity =>
        {
            entity.ToTable("LeaveRequests");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Type).HasConversion<string>().HasMaxLength(30);
            entity.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(l => l.Reason).HasMaxLength(400);
            entity.HasIndex(l => new { l.EmployeeId, l.FromDate });
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("Permissions");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Kind).HasConversion<string>().HasMaxLength(30);
            entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            entity.Ignore(p => p.DurationMinutes);
            entity.HasIndex(p => new { p.EmployeeId, p.Date });
        });

        modelBuilder.Entity<OvertimeRequest>(entity =>
        {
            entity.ToTable("OvertimeRequests");
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(o => new { o.EmployeeId, o.Date });
        });

        modelBuilder.Entity<PayrollAttendanceSummary>(entity =>
        {
            entity.ToTable("PayrollAttendanceSummary");
            entity.HasKey(p => p.Id);
            entity.Ignore(p => p.PayableDays);
            entity.HasIndex(p => new { p.EmployeeId, p.PeriodStart, p.PeriodEnd }).IsUnique();
        });
    }
}
