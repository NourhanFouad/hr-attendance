namespace HrAttendance.Domain.Employees;

/// <summary>An employee whose attendance is tracked.</summary>
public class Employee
{
    public int Id { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>The identifier the attendance device sends for this employee.</summary>
    public string DeviceUserId { get; set; } = string.Empty;

    public decimal BasicSalary { get; set; }
}
