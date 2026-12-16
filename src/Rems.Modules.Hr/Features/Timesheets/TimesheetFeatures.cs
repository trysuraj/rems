using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr.Features.Timesheets;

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

internal static class TimesheetProjection
{
    public static TimesheetItemDto Item(Timesheet sheet) =>
        new(
            sheet.Id,
            sheet.EmployeeId,
            sheet.Employee?.Number ?? string.Empty,
            sheet.Employee?.FullName ?? string.Empty,
            sheet.PeriodStart,
            sheet.PeriodEnd,
            sheet.HoursWorked,
            sheet.OvertimeHours,
            sheet.Status.ToString(),
            sheet.Notes,
            sheet.DecisionNote);
}

internal static class TimesheetLoader
{
    public static async Task<Employee> LoadEmployeeAsync(
        IApplicationDbContext db,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        await db.Set<Employee>()
            .Include(e => e.Timesheets)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
        ?? throw new NotFoundException("Employee", employeeId);

    public static async Task<(Employee Employee, Timesheet Sheet)> LoadAsync(
        IApplicationDbContext db,
        Guid timesheetId,
        CancellationToken cancellationToken)
    {
        var employeeId = await db.Set<Timesheet>().AsNoTracking()
            .Where(t => t.Id == timesheetId)
            .Select(t => (Guid?)t.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Timesheet", timesheetId);

        var employee = await LoadEmployeeAsync(db, employeeId, cancellationToken);
        var sheet = employee.Timesheets.FirstOrDefault(t => t.Id == timesheetId)
            ?? throw new NotFoundException("Timesheet", timesheetId);

        return (employee, sheet);
    }
}

public sealed record ListTimesheetsQuery(
    string? Search,
    TimesheetStatus? Status,
    PageRequest Page) : IQuery<PagedResult<TimesheetItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.read";
}

internal sealed class ListTimesheetsHandler(IApplicationDbContext db)
    : IQueryHandler<ListTimesheetsQuery, PagedResult<TimesheetItemDto>>
{
    public async Task<PagedResult<TimesheetItemDto>> Handle(
        ListTimesheetsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Timesheet>().AsNoTracking()
            .Include(t => t.Employee)
            .AsQueryable();

        if (request.Status.HasValue) query = query.Where(t => t.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => (t.Notes != null && t.Notes.Contains(term))
                || (t.Employee != null && (t.Employee.FirstName.Contains(term)
                    || t.Employee.LastName.Contains(term)
                    || t.Employee.Number.Contains(term))));
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderBy(t => t.Status == TimesheetStatus.Approved || t.Status == TimesheetStatus.Rejected
                ? 1
                : 0)
            .ThenByDescending(t => t.PeriodStart)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TimesheetItemDto>(
            records.Select(TimesheetProjection.Item).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record LogTimesheetCommand(
    Guid EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal HoursWorked,
    decimal OvertimeHours,
    string? Notes) : ICommand<TimesheetItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.create";
}

internal sealed class LogTimesheetValidator : AbstractValidator<LogTimesheetCommand>
{
    public LogTimesheetValidator()
    {
        RuleFor(x => x.PeriodStart).NotEmpty();
        RuleFor(x => x.PeriodEnd).NotEmpty();
        RuleFor(x => x.HoursWorked).InclusiveBetween(0, 400);
        RuleFor(x => x.OvertimeHours).InclusiveBetween(0, 200);
        RuleFor(x => x.Notes).MaximumLength(600);
    }
}

internal sealed class LogTimesheetHandler(IApplicationDbContext db)
    : ICommandHandler<LogTimesheetCommand, TimesheetItemDto>
{
    public async Task<TimesheetItemDto> Handle(
        LogTimesheetCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await TimesheetLoader.LoadEmployeeAsync(db, request.EmployeeId, cancellationToken);

        await EnsureNoOverlapAsync(db, employee.Id, null, request.PeriodStart, request.PeriodEnd,
            cancellationToken);

        var sheet = employee.LogTimesheet(request.PeriodStart, request.PeriodEnd,
            request.HoursWorked, request.OvertimeHours, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return TimesheetProjection.Item(sheet);
    }

    internal static async Task EnsureNoOverlapAsync(
        IApplicationDbContext db,
        Guid employeeId,
        Guid? excludeId,
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken)
    {
        var overlap = await db.Set<Timesheet>().AsNoTracking()
            .Where(t => t.EmployeeId == employeeId
                && t.Status != TimesheetStatus.Rejected
                && (excludeId == null || t.Id != excludeId)
                && t.PeriodStart <= end
                && t.PeriodEnd >= start)
            .AnyAsync(cancellationToken);
        if (overlap)
            throw new DomainException("hr.timesheet.overlap",
                "This employee already has a timesheet covering part of the requested period.");
    }
}

public sealed record UpdateTimesheetCommand(
    Guid TimesheetId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal HoursWorked,
    decimal OvertimeHours,
    string? Notes) : ICommand<TimesheetItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.update";
}

internal sealed class UpdateTimesheetValidator : AbstractValidator<UpdateTimesheetCommand>
{
    public UpdateTimesheetValidator()
    {
        RuleFor(x => x.PeriodStart).NotEmpty();
        RuleFor(x => x.PeriodEnd).NotEmpty();
        RuleFor(x => x.HoursWorked).InclusiveBetween(0, 400);
        RuleFor(x => x.OvertimeHours).InclusiveBetween(0, 200);
        RuleFor(x => x.Notes).MaximumLength(600);
    }
}

internal sealed class UpdateTimesheetHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateTimesheetCommand, TimesheetItemDto>
{
    public async Task<TimesheetItemDto> Handle(
        UpdateTimesheetCommand request,
        CancellationToken cancellationToken)
    {
        var (_, sheet) = await TimesheetLoader.LoadAsync(db, request.TimesheetId, cancellationToken);

        await LogTimesheetHandler.EnsureNoOverlapAsync(db, sheet.EmployeeId, sheet.Id,
            request.PeriodStart, request.PeriodEnd, cancellationToken);

        sheet.Update(request.PeriodStart, request.PeriodEnd, request.HoursWorked,
            request.OvertimeHours, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return TimesheetProjection.Item(sheet);
    }
}

public sealed record SubmitTimesheetCommand(Guid TimesheetId)
    : ICommand<TimesheetItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.submit";
}

internal sealed class SubmitTimesheetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<SubmitTimesheetCommand, TimesheetItemDto>
{
    public async Task<TimesheetItemDto> Handle(
        SubmitTimesheetCommand request,
        CancellationToken cancellationToken)
    {
        var (_, sheet) = await TimesheetLoader.LoadAsync(db, request.TimesheetId, cancellationToken);
        sheet.Submit(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return TimesheetProjection.Item(sheet);
    }
}

public sealed record ApproveTimesheetCommand(Guid TimesheetId, string? Note)
    : ICommand<TimesheetItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.approve";
}

internal sealed class ApproveTimesheetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ApproveTimesheetCommand, TimesheetItemDto>
{
    public async Task<TimesheetItemDto> Handle(
        ApproveTimesheetCommand request,
        CancellationToken cancellationToken)
    {
        var (_, sheet) = await TimesheetLoader.LoadAsync(db, request.TimesheetId, cancellationToken);
        sheet.Approve(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return TimesheetProjection.Item(sheet);
    }
}

public sealed record RejectTimesheetCommand(Guid TimesheetId, string Note)
    : ICommand<TimesheetItemDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.timesheets.approve";
}

internal sealed class RejectTimesheetValidator : AbstractValidator<RejectTimesheetCommand>
{
    public RejectTimesheetValidator() => RuleFor(x => x.Note).NotEmpty().MaximumLength(300);
}

internal sealed class RejectTimesheetHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RejectTimesheetCommand, TimesheetItemDto>
{
    public async Task<TimesheetItemDto> Handle(
        RejectTimesheetCommand request,
        CancellationToken cancellationToken)
    {
        var (_, sheet) = await TimesheetLoader.LoadAsync(db, request.TimesheetId, cancellationToken);
        sheet.Reject(clock.UtcNow, request.Note);
        await db.SaveChangesAsync(cancellationToken);

        return TimesheetProjection.Item(sheet);
    }
}
