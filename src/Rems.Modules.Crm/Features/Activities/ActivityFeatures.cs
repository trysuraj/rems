using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Crm.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Crm.Features.Activities;

public sealed record ActivityDto(
    Guid Id,
    Guid LeadId,
    string LeadName,
    string Type,
    string Subject,
    string? Notes,
    DateTimeOffset? DueAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);

public sealed record CreateActivityCommand(
    Guid LeadId,
    ActivityType Type,
    string Subject,
    string? Notes,
    DateTimeOffset? DueAt) : ICommand<ActivityDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.activities.create";
}

internal sealed class CreateActivityValidator : FluentValidation.AbstractValidator<CreateActivityCommand>
{
    public CreateActivityValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

internal sealed class CreateActivityHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateActivityCommand, ActivityDto>
{
    public async Task<ActivityDto> Handle(CreateActivityCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Set<Lead>().FirstOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken)
            ?? throw new NotFoundException("Lead", request.LeadId);

        var activity = new LeadActivity
        {
            LeadId = lead.Id,
            Type = request.Type,
            Subject = request.Subject.Trim(),
            Notes = request.Notes,
            DueAt = request.DueAt,
            OwnerUserId = currentUser.UserId
        };

        db.Set<LeadActivity>().Add(activity);
        await db.SaveChangesAsync(cancellationToken);

        return new ActivityDto(activity.Id, lead.Id, lead.FullName, activity.Type.ToString(), activity.Subject,
            activity.Notes, activity.DueAt, activity.CompletedAt, activity.CreatedAt);
    }
}

public sealed record ListActivitiesQuery(Guid LeadId, PageRequest Page)
    : IQuery<PagedResult<ActivityDto>>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.activities.read";
}

internal sealed class ListActivitiesHandler(IApplicationDbContext db)
    : IQueryHandler<ListActivitiesQuery, PagedResult<ActivityDto>>
{
    public async Task<PagedResult<ActivityDto>> Handle(ListActivitiesQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<LeadActivity>().AsNoTracking().Where(a => a.LeadId == request.LeadId);
        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(a => new ActivityDto(a.Id, a.LeadId, a.Lead!.FirstName + " " + a.Lead.LastName,
                a.Type.ToString(), a.Subject, a.Notes, a.DueAt, a.CompletedAt, a.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<ActivityDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record CompleteActivityCommand(Guid Id) : ICommand<ActivityDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.activities.update";
}

internal sealed class CompleteActivityHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteActivityCommand, ActivityDto>
{
    public async Task<ActivityDto> Handle(CompleteActivityCommand request, CancellationToken cancellationToken)
    {
        var activity = await db.Set<LeadActivity>().Include(a => a.Lead)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Activity", request.Id);

        activity.CompletedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return new ActivityDto(activity.Id, activity.LeadId, activity.Lead?.FullName ?? string.Empty,
            activity.Type.ToString(), activity.Subject, activity.Notes, activity.DueAt, activity.CompletedAt,
            activity.CreatedAt);
    }
}
