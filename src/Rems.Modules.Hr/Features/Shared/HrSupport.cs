using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;

namespace Rems.Modules.Hr.Features.Shared;

internal static class HrNumbers
{
    public static async Task<string> NextEmployeeAsync(
        IApplicationDbContext db,
        CancellationToken cancellationToken)
    {
        const string prefix = "EMP-";
        var last = await db.Set<Employee>()
            .IgnoreQueryFilters()
            .Where(e => e.Number.StartsWith(prefix))
            .OrderByDescending(e => e.Number)
            .Select(e => e.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

/// <summary>
/// Working-day and payroll arithmetic. Leave is counted in Monday-to-Friday working days,
/// and payroll preparation is derived from salary, allowances and unpaid leave in the month.
/// </summary>
public static class HrMath
{
    public static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static int WorkingDays(DateOnly start, DateOnly end)
    {
        if (end < start) return 0;

        var days = 0;
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) days++;
        }

        return days;
    }

    public static int WorkingDaysInMonth(int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        return WorkingDays(start, start.AddMonths(1).AddDays(-1));
    }

    public static int OverlapWorkingDays(
        DateOnly start,
        DateOnly end,
        DateOnly rangeStart,
        DateOnly rangeEnd)
    {
        var from = start > rangeStart ? start : rangeStart;
        var to = end < rangeEnd ? end : rangeEnd;
        return to < from ? 0 : WorkingDays(from, to);
    }

    public static decimal MonthlyGross(Employee employee) =>
        Round(employee.BaseSalary + employee.HousingAllowance + employee.TransportAllowance);

    public static decimal MonthlyAllowances(Employee employee) =>
        Round(employee.HousingAllowance + employee.TransportAllowance);

    public static decimal UnpaidDeduction(decimal gross, int workingDays, int unpaidDays)
    {
        if (gross <= 0 || workingDays <= 0 || unpaidDays <= 0) return 0m;

        var deduction = Round(gross / workingDays * unpaidDays);
        return deduction > gross ? gross : deduction;
    }
}
