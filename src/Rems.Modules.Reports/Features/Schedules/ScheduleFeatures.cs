using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Evaluation;
using Rems.Modules.Reports.Features.Kpis;
using Rems.Modules.Reports.Features.Runs;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Reports.Features.Schedules;

public sealed record ReportScheduleDto(
    Guid Id,
    string Number,
    string Name,
    string Dataset,
    string DatasetName,
    string Format,
    string Frequency,
    string Recipients,
    string Status,
    DateTimeOffset? NextRunAt,
    DateTimeOffset? LastRunAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

internal static class ScheduleProjection
{
    public static ReportScheduleDto Detail(ReportSchedule schedule) =>
        new(
            schedule.Id,
            schedule.Number,
            schedule.Name,
            schedule.Dataset,
            DatasetCatalog.Find(schedule.Dataset)?.Name ?? schedule.Dataset,
            schedule.Format.ToString(),
            schedule.Frequency.ToString(),
            schedule.Recipients,
            schedule.Status.ToString(),
            schedule.NextRunAt,
            schedule.LastRunAt,
            schedule.CreatedAt,
            schedule.ModifiedAt);
}

internal static class ScheduleLoader
{
    public static async Task<ReportSchedule> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<ReportSchedule>()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new NotFoundException("Report schedule", id);

    public static async Task<ReportSchedule> LoadReadOnlyAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<ReportSchedule>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw new NotFoundException("Report schedule", id);
}

public sealed record ListReportSchedulesQuery(
    string? Search,
    ScheduleFrequency? Frequency,
    ScheduleStatus? Status,
    PageRequest Page) : IQuery<PagedResult<ReportScheduleDto>>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.read";
}

internal sealed class ListReportSchedulesHandler(IApplicationDbContext db)
    : IQueryHandler<ListReportSchedulesQuery, PagedResult<ReportScheduleDto>>
{
    public async Task<PagedResult<ReportScheduleDto>> Handle(
        ListReportSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<ReportSchedule>().AsNoTracking().AsQueryable();

        if (request.Frequency.HasValue) query = query.Where(s => s.Frequency == request.Frequency.Value);
        if (request.Status.HasValue) query = query.Where(s => s.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s => s.Number.Contains(term)
                || s.Name.Contains(term)
                || s.Dataset.Contains(term)
                || s.Recipients.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var schedules = await query
            .OrderBy(s => s.Status == ScheduleStatus.Paused ? 1 : 0)
            .ThenBy(s => s.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ReportScheduleDto>(
            schedules.Select(ScheduleProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetReportScheduleQuery(Guid Id) : IQuery<ReportScheduleDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.read";
}

internal sealed class GetReportScheduleHandler(IApplicationDbContext db)
    : IQueryHandler<GetReportScheduleQuery, ReportScheduleDto>
{
    public async Task<ReportScheduleDto> Handle(
        GetReportScheduleQuery request,
        CancellationToken cancellationToken)
    {
        var schedule = await ScheduleLoader.LoadReadOnlyAsync(db, request.Id, cancellationToken);
        return ScheduleProjection.Detail(schedule);
    }
}

public sealed record CreateReportScheduleCommand(
    string Name,
    string Dataset,
    ExportFormat Format,
    ScheduleFrequency Frequency,
    string Recipients) : ICommand<ReportScheduleDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.create";
}

internal sealed class CreateReportScheduleValidator : AbstractValidator<CreateReportScheduleCommand>
{
    public CreateReportScheduleValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(ReportSchedule.MaxNameLength);
        RuleFor(x => x.Dataset).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Format).IsInEnum();
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.Recipients).NotEmpty().MaximumLength(ReportSchedule.MaxRecipientsLength);
    }
}

internal sealed class CreateReportScheduleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateReportScheduleCommand, ReportScheduleDto>
{
    public async Task<ReportScheduleDto> Handle(
        CreateReportScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var number = await ReportNumbers.NextScheduleAsync(db, clock, cancellationToken);
        var schedule = ReportSchedule.Create(number, request.Name, request.Dataset,
            request.Format, request.Frequency, request.Recipients, clock.UtcNow);
        db.Set<ReportSchedule>().Add(schedule);
        await db.SaveChangesAsync(cancellationToken);

        return ScheduleProjection.Detail(schedule);
    }
}

public sealed record UpdateReportScheduleCommand(
    Guid Id,
    string Name,
    string Dataset,
    ExportFormat Format,
    ScheduleFrequency Frequency,
    string Recipients) : ICommand<ReportScheduleDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.update";
}

internal sealed class UpdateReportScheduleValidator : AbstractValidator<UpdateReportScheduleCommand>
{
    public UpdateReportScheduleValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(ReportSchedule.MaxNameLength);
        RuleFor(x => x.Dataset).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Format).IsInEnum();
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.Recipients).NotEmpty().MaximumLength(ReportSchedule.MaxRecipientsLength);
    }
}

internal sealed class UpdateReportScheduleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateReportScheduleCommand, ReportScheduleDto>
{
    public async Task<ReportScheduleDto> Handle(
        UpdateReportScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var schedule = await ScheduleLoader.LoadAsync(db, request.Id, cancellationToken);
        schedule.Update(request.Name, request.Dataset, request.Format, request.Frequency,
            request.Recipients, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return ScheduleProjection.Detail(schedule);
    }
}

public sealed record PauseReportScheduleCommand(Guid Id) : ICommand<ReportScheduleDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.pause";
}

internal sealed class PauseReportScheduleHandler(IApplicationDbContext db)
    : ICommandHandler<PauseReportScheduleCommand, ReportScheduleDto>
{
    public async Task<ReportScheduleDto> Handle(
        PauseReportScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var schedule = await ScheduleLoader.LoadAsync(db, request.Id, cancellationToken);
        schedule.Pause();
        await db.SaveChangesAsync(cancellationToken);

        return ScheduleProjection.Detail(schedule);
    }
}

public sealed record ResumeReportScheduleCommand(Guid Id) : ICommand<ReportScheduleDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.resume";
}

internal sealed class ResumeReportScheduleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ResumeReportScheduleCommand, ReportScheduleDto>
{
    public async Task<ReportScheduleDto> Handle(
        ResumeReportScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var schedule = await ScheduleLoader.LoadAsync(db, request.Id, cancellationToken);
        schedule.Resume(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return ScheduleProjection.Detail(schedule);
    }
}

public sealed record RunReportScheduleCommand(Guid Id) : ICommand<ReportRunDto>, ISecuredRequest
{
    public string? RequiredModule => "reports";
    public string? RequiredPermission => "reports.schedules.run";
}

internal sealed class RunReportScheduleHandler(
    IApplicationDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    ReportQueryRunner runner)
    : ICommandHandler<RunReportScheduleCommand, ReportRunDto>
{
    public async Task<ReportRunDto> Handle(
        RunReportScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var schedule = await ScheduleLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        var rowCount = await runner.CountDatasetRowsAsync(schedule.Dataset, cancellationToken);
        var triggeredBy = currentUser.DisplayName ?? currentUser.Email ?? "System";
        var run = ReportRun.Capture(schedule, rowCount, now, triggeredBy);
        schedule.MarkRun(now);
        db.Set<ReportRun>().Add(run);
        await db.SaveChangesAsync(cancellationToken);

        return RunProjection.Detail(run);
    }
}
