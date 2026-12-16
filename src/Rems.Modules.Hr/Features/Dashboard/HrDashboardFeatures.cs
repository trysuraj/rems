using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Employees;
using Rems.Modules.Hr.Features.Leave;
using Rems.Modules.Hr.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Hr.Features.Dashboard;

public sealed record HrChartPointDto(string Label, decimal Value);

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

public sealed record GetHrDashboardQuery : IQuery<HrDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.dashboard.read";
}

internal sealed class GetHrDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetHrDashboardQuery, HrDashboardDto>
{
    public async Task<HrDashboardDto> Handle(
        GetHrDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var employees = await db.Set<Employee>().AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Leave)
            .ToListAsync(cancellationToken);

        var recentLeave = await db.Set<LeaveRequest>().AsNoTracking()
            .Include(l => l.Employee)
            .ThenInclude(e => e!.Department)
            .Where(l => l.Status == LeaveStatus.Pending)
            .OrderBy(l => l.StartDate)
            .Take(6)
            .ToListAsync(cancellationToken);

        var pendingLeave = await db.Set<LeaveRequest>().AsNoTracking()
            .CountAsync(l => l.Status == LeaveStatus.Pending, cancellationToken);

        var active = employees.Where(e => e.Status != EmployeeStatus.Exited).ToArray();
        var onLeaveToday = active.Count(e => e.Leave.Any(l =>
            l.Status == LeaveStatus.Approved && l.StartDate <= today && l.EndDate >= today));

        var openTimesheets = await db.Set<Timesheet>().AsNoTracking()
            .CountAsync(t => t.Status == TimesheetStatus.Draft || t.Status == TimesheetStatus.Submitted,
                cancellationToken);

        var departments = await db.Set<Department>().AsNoTracking()
            .CountAsync(d => d.IsActive, cancellationToken);

        var headcountByDepartment = active
            .GroupBy(e => e.Department?.Name ?? "Unassigned")
            .Select(g => new HrChartPointDto(g.Key, g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToArray();

        var year = today.Year;
        var approvedLeave = await db.Set<LeaveRequest>().AsNoTracking()
            .Where(l => l.Status == LeaveStatus.Approved && l.StartDate.Year == year)
            .ToListAsync(cancellationToken);

        var months = new List<HrChartPointDto>(12);
        for (var month = 1; month <= 12; month++)
        {
            var label = new DateOnly(year, month, 1).ToString("MMM");
            var days = approvedLeave
                .Where(l => l.StartDate.Month == month)
                .Sum(l => l.Days);
            months.Add(new HrChartPointDto(label, days));
        }

        return new HrDashboardDto(
            active.Length,
            employees.Count(e => e.Status == EmployeeStatus.Active),
            employees.Count(e => e.Status == EmployeeStatus.Suspended),
            employees.Count(e => e.Status == EmployeeStatus.Exited),
            onLeaveToday,
            pendingLeave,
            openTimesheets,
            departments,
            HrMath.Round(active.Sum(HrMath.MonthlyGross)),
            today,
            headcountByDepartment,
            months,
            active
                .OrderByDescending(e => e.HireDate)
                .ThenBy(e => e.FirstName)
                .Take(5)
                .Select(EmployeeProjection.ListItem)
                .ToArray(),
            recentLeave.Select(LeaveProjection.Item).ToArray());
    }
}
