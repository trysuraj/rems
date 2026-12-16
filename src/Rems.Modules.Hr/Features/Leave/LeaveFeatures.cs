using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr.Features.Leave;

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

internal static class LeaveProjection
{
    public static LeaveItemDto Item(LeaveRequest leave) =>
        new(
            leave.Id,
            leave.EmployeeId,
            leave.Employee?.Number ?? string.Empty,
            leave.Employee?.FullName ?? string.Empty,
            leave.Employee?.Department?.Name ?? string.Empty,
            leave.Type.ToString(),
            leave.StartDate,
            leave.EndDate,
            leave.Days,
            leave.Reason,
            leave.Status.ToString(),
            leave.DecisionNote);
}

internal static class LeaveLoader
{
    public static async Task<Employee> LoadEmployeeAsync(
        IApplicationDbContext db,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        await db.Set<Employee>()
            .Include(e => e.Department)
            .Include(e => e.Leave)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
        ?? throw new NotFoundException("Employee", employeeId);

    public static async Task<(Employee Employee, LeaveRequest Leave)> LoadAsync(
        IApplicationDbContext db,
        Guid leaveId,
        CancellationToken cancellationToken)
    {
        var employeeId = await db.Set<LeaveRequest>().AsNoTracking()
            .Where(l => l.Id == leaveId)
            .Select(l => (Guid?)l.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Leave request", leaveId);

        var employee = await LoadEmployeeAsync(db, employeeId, cancellationToken);
        var leave = employee.Leave.FirstOrDefault(l => l.Id == leaveId)
            ?? throw new NotFoundException("Leave request", leaveId);

        return (employee, leave);
    }
}

public sealed record ListLeaveQuery(
    string? Search,
    LeaveStatus? Status,
    PageRequest Page) : IQuery<PagedResult<LeaveItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.leave.read";
}

internal sealed class ListLeaveHandler(IApplicationDbContext db)
    : IQueryHandler<ListLeaveQuery, PagedResult<LeaveItemDto>>
{
    public async Task<PagedResult<LeaveItemDto>> Handle(
        ListLeaveQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<LeaveRequest>().AsNoTracking()
            .Include(l => l.Employee)
            .ThenInclude(e => e!.Department)
            .AsQueryable();

        if (request.Status.HasValue) query = query.Where(l => l.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(l => l.Reason.Contains(term)
                || (l.Employee != null && (l.Employee.FirstName.Contains(term)
                    || l.Employee.LastName.Contains(term)
                    || l.Employee.Number.Contains(term))));
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderBy(l => l.Status == LeaveStatus.Pending ? 0 : 1)
            .ThenByDescending(l => l.StartDate)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<LeaveItemDto>(
            records.Select(LeaveProjection.Item).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record RequestLeaveCommand(
    Guid EmployeeId,
    LeaveType Type,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason) : ICommand<LeaveItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.leave.create";
}

internal sealed class RequestLeaveValidator : AbstractValidator<RequestLeaveCommand>
{
    public RequestLeaveValidator()
    {
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.EndDate).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(400);
    }
}

internal sealed class RequestLeaveHandler(IApplicationDbContext db)
    : ICommandHandler<RequestLeaveCommand, LeaveItemDto>
{
    public async Task<LeaveItemDto> Handle(
        RequestLeaveCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await LeaveLoader.LoadEmployeeAsync(db, request.EmployeeId, cancellationToken);

        var overlap = await db.Set<LeaveRequest>().AsNoTracking()
            .Where(l => l.EmployeeId == employee.Id
                && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved)
                && l.StartDate <= request.EndDate
                && l.EndDate >= request.StartDate)
            .AnyAsync(cancellationToken);
        if (overlap)
            throw new DomainException("hr.leave.overlap",
                "This employee already has pending or approved leave in the requested range.");

        var leave = employee.RequestLeave(request.Type, request.StartDate, request.EndDate,
            request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        return LeaveProjection.Item(leave);
    }
}

public sealed record ApproveLeaveCommand(Guid LeaveId, string? Note)
    : ICommand<LeaveItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.leave.approve";
}

internal sealed class ApproveLeaveHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ApproveLeaveCommand, LeaveItemDto>
{
    public async Task<LeaveItemDto> Handle(
        ApproveLeaveCommand request,
        CancellationToken cancellationToken)
    {
        var (_, leave) = await LeaveLoader.LoadAsync(db, request.LeaveId, cancellationToken);
        leave.Approve(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return LeaveProjection.Item(leave);
    }
}

public sealed record RejectLeaveCommand(Guid LeaveId, string Note)
    : ICommand<LeaveItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.leave.approve";
}

internal sealed class RejectLeaveValidator : AbstractValidator<RejectLeaveCommand>
{
    public RejectLeaveValidator() => RuleFor(x => x.Note).NotEmpty().MaximumLength(300);
}

internal sealed class RejectLeaveHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RejectLeaveCommand, LeaveItemDto>
{
    public async Task<LeaveItemDto> Handle(
        RejectLeaveCommand request,
        CancellationToken cancellationToken)
    {
        var (_, leave) = await LeaveLoader.LoadAsync(db, request.LeaveId, cancellationToken);
        leave.Reject(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return LeaveProjection.Item(leave);
    }
}

public sealed record CancelLeaveCommand(Guid LeaveId) : ICommand<LeaveItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.leave.cancel";
}

internal sealed class CancelLeaveHandler(IApplicationDbContext db)
    : ICommandHandler<CancelLeaveCommand, LeaveItemDto>
{
    public async Task<LeaveItemDto> Handle(
        CancelLeaveCommand request,
        CancellationToken cancellationToken)
    {
        var (_, leave) = await LeaveLoader.LoadAsync(db, request.LeaveId, cancellationToken);
        leave.Cancel();
        await db.SaveChangesAsync(cancellationToken);

        return LeaveProjection.Item(leave);
    }
}
