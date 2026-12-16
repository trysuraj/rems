namespace Rems.Web.Models;

public sealed record HrChartPointDto(string Label, decimal Value);

public sealed record DepartmentOptionDto(Guid Id, string Code, string Name);

public sealed record DepartmentDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    int EmployeeCount);

public sealed record LeaveItemDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string DepartmentName,
    string Type,
    DateOnly StartDate,
    DateOnly EndDate,
    int Days,
    string Reason,
    string Status,
    string? DecisionNote);

public sealed record TimesheetItemDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal HoursWorked,
    decimal OvertimeHours,
    string Status,
    string? Notes,
    string? DecisionNote);

public sealed record EmployeeListItemDto(
    Guid Id,
    string Number,
    string FullName,
    string? Email,
    string JobTitle,
    string DepartmentName,
    string EmploymentType,
    string Status,
    DateOnly HireDate,
    decimal MonthlyGross,
    string Currency);

public sealed record EmployeeDto(
    Guid Id,
    string Number,
    string FirstName,
    string LastName,
    string FullName,
    string? Email,
    string? Phone,
    string JobTitle,
    Guid DepartmentId,
    string DepartmentName,
    string EmploymentType,
    string Status,
    DateOnly HireDate,
    DateOnly? ExitDate,
    string? ExitReason,
    decimal BaseSalary,
    decimal HousingAllowance,
    decimal TransportAllowance,
    decimal MonthlyGross,
    string Currency,
    int AnnualLeaveDays,
    int ApprovedLeaveDays,
    int RemainingLeaveDays,
    string? Notes,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<LeaveItemDto> Leave,
    IReadOnlyList<TimesheetItemDto> Timesheets);

public sealed record PayrollLineDto(
    Guid EmployeeId,
    string Number,
    string EmployeeName,
    string DepartmentName,
    string EmploymentType,
    decimal BaseSalary,
    decimal Allowances,
    int UnpaidLeaveDays,
    decimal Deduction,
    decimal Gross,
    decimal Payable,
    string Currency);

public sealed record PayrollDto(
    int Year,
    int Month,
    int WorkingDays,
    int Headcount,
    decimal TotalGross,
    decimal TotalAllowances,
    int UnpaidLeaveDays,
    decimal TotalDeductions,
    decimal TotalPayable,
    string Currency,
    PagedResult<PayrollLineDto> Lines);

public sealed record HrDashboardDto(
    int Headcount,
    int ActiveEmployees,
    int SuspendedEmployees,
    int ExitedEmployees,
    int OnLeaveToday,
    int PendingLeave,
    int OpenTimesheets,
    int Departments,
    decimal MonthlyPayroll,
    DateOnly AsOf,
    IReadOnlyList<HrChartPointDto> HeadcountByDepartment,
    IReadOnlyList<HrChartPointDto> LeaveDaysByMonth,
    IReadOnlyList<EmployeeListItemDto> RecentEmployees,
    IReadOnlyList<LeaveItemDto> PendingLeaveRequests);
