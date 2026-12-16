using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Employees;
using Rems.Modules.Hr.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr.Features.Payroll;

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

public sealed record GetPayrollQuery(
    int? Year,
    int? Month,
    string? Search,
    PageRequest Page) : IQuery<PayrollDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.payroll.read";
}

internal sealed class GetPayrollHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetPayrollQuery, PayrollDto>
{
    public async Task<PayrollDto> Handle(
        GetPayrollQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var year = request.Year ?? today.Year;
        var month = request.Month ?? today.Month;
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new DomainException("hr.payroll.period", "Select a valid payroll year and month.");

        var page = request.Page;
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var workingDays = HrMath.WorkingDaysInMonth(year, month);

        var employees = await db.Set<Employee>().AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Leave)
            .Where(e => e.HireDate <= monthEnd
                && (e.ExitDate == null || e.ExitDate >= monthStart))
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            employees = employees.Where(e => e.Number.Contains(term)
                || e.FirstName.Contains(term)
                || e.LastName.Contains(term)
                || (e.Department != null && e.Department.Name.Contains(term))).ToList();
        }

        employees = employees
            .OrderBy(e => e.Department?.Name)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ToList();

        var currency = employees.Select(e => e.Currency).FirstOrDefault() ?? "USD";
        var lines = employees.Select(e => Line(e, year, month, workingDays)).ToArray();

        var totalGross = lines.Sum(l => l.Gross);
        var totalAllowances = lines.Sum(l => l.Allowances);
        var totalDeductions = lines.Sum(l => l.Deduction);
        var totalPayable = lines.Sum(l => l.Payable);
        var unpaidDays = lines.Sum(l => l.UnpaidLeaveDays);

        return new PayrollDto(
            year,
            month,
            workingDays,
            lines.Length,
            HrMath.Round(totalGross),
            HrMath.Round(totalAllowances),
            unpaidDays,
            HrMath.Round(totalDeductions),
            HrMath.Round(totalPayable),
            currency,
            new PagedResult<PayrollLineDto>(
                lines.Skip(page.Skip).Take(page.SafePageSize).ToArray(),
                page.SafePage,
                page.SafePageSize,
                lines.Length));
    }

    private static PayrollLineDto Line(Employee employee, int year, int month, int workingDays)
    {
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var unpaidDays = employee.Leave
            .Where(l => l.Type == LeaveType.Unpaid && l.Status == LeaveStatus.Approved)
            .Sum(l => HrMath.OverlapWorkingDays(l.StartDate, l.EndDate, monthStart, monthEnd));

        var allowances = HrMath.MonthlyAllowances(employee);
        var gross = HrMath.MonthlyGross(employee);
        var deduction = HrMath.UnpaidDeduction(gross, workingDays, unpaidDays);

        return new PayrollLineDto(
            employee.Id,
            employee.Number,
            employee.FullName,
            employee.Department?.Name ?? string.Empty,
            employee.EmploymentType.ToString(),
            employee.BaseSalary,
            allowances,
            unpaidDays,
            deduction,
            gross,
            HrMath.Round(gross - deduction),
            employee.Currency);
    }
}
