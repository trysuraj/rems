using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.HelpDesk.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.HelpDesk.Features.Tickets;

public sealed record TicketDto(
    Guid Id,
    string Number,
    string Subject,
    string Description,
    string Category,
    string Priority,
    string Channel,
    string RequesterName,
    string RequesterEmail,
    string? Assignee,
    string Status,
    DateTimeOffset ResponseDueAt,
    DateTimeOffset ResolutionDueAt,
    DateTimeOffset? FirstRespondedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    string? PendingReason,
    string? ResolutionSummary,
    string SlaState,
    int? CsatRating,
    string? CsatComment,
    DateTimeOffset? CsatSubmittedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record TicketListItemDto(
    Guid Id,
    string Number,
    string Subject,
    string Description,
    string Category,
    string Priority,
    string Channel,
    string RequesterName,
    string RequesterEmail,
    string? Assignee,
    string Status,
    DateTimeOffset ResolutionDueAt,
    string SlaState,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset? CreatedAt);

internal static class TicketProjection
{
    public static TicketDto Detail(SupportTicket ticket, CsatResponse? csat, DateTimeOffset now) =>
        new(
            ticket.Id,
            ticket.Number,
            ticket.Subject,
            ticket.Description,
            ticket.Category,
            ticket.Priority.ToString(),
            ticket.Channel.ToString(),
            ticket.RequesterName,
            ticket.RequesterEmail,
            ticket.Assignee,
            ticket.Status.ToString(),
            ticket.ResponseDueAt,
            ticket.ResolutionDueAt,
            ticket.FirstRespondedAt,
            ticket.ResolvedAt,
            ticket.ClosedAt,
            ticket.CancelledAt,
            ticket.CancelReason,
            ticket.PendingReason,
            ticket.ResolutionSummary,
            ticket.SlaState(now),
            csat?.Rating,
            csat?.Comment,
            csat?.SubmittedAt,
            ticket.CreatedAt,
            ticket.ModifiedAt);

    public static TicketListItemDto ListItem(SupportTicket ticket, DateTimeOffset now) =>
        new(
            ticket.Id,
            ticket.Number,
            ticket.Subject,
            ticket.Description,
            ticket.Category,
            ticket.Priority.ToString(),
            ticket.Channel.ToString(),
            ticket.RequesterName,
            ticket.RequesterEmail,
            ticket.Assignee,
            ticket.Status.ToString(),
            ticket.ResolutionDueAt,
            ticket.SlaState(now),
            ticket.ModifiedAt,
            ticket.CreatedAt);
}

internal static class TicketLoader
{
    public static async Task<SupportTicket> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<SupportTicket>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
        ?? throw new NotFoundException("Support ticket", id);

    public static async Task<TicketDto> DetailAsync(
        IApplicationDbContext db,
        SupportTicket ticket,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var csat = await db.Set<CsatResponse>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.TicketId == ticket.Id, cancellationToken);
        return TicketProjection.Detail(ticket, csat, now);
    }

    public static async Task<TicketDto> DetailAsync(
        IApplicationDbContext db,
        Guid id,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ticket = await db.Set<SupportTicket>().AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("Support ticket", id);
        var csat = await db.Set<CsatResponse>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.TicketId == ticket.Id, cancellationToken);
        return TicketProjection.Detail(ticket, csat, now);
    }
}

internal static class TicketNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"TKT-{clock.Today.Year:0000}-";
        var last = await db.Set<SupportTicket>()
            .IgnoreQueryFilters()
            .Where(t => t.Number.StartsWith(prefix))
            .OrderByDescending(t => t.Number)
            .Select(t => t.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListTicketsQuery(
    string? Search,
    TicketStatus? Status,
    TicketPriority? Priority,
    TicketChannel? Channel,
    PageRequest Page) : IQuery<PagedResult<TicketListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.read";
}

internal sealed class ListTicketsHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<ListTicketsQuery, PagedResult<TicketListItemDto>>
{
    public async Task<PagedResult<TicketListItemDto>> Handle(
        ListTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<SupportTicket>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue) query = query.Where(t => t.Status == request.Status.Value);
        if (request.Priority.HasValue) query = query.Where(t => t.Priority == request.Priority.Value);
        if (request.Channel.HasValue) query = query.Where(t => t.Channel == request.Channel.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Number.Contains(term)
                || t.Subject.Contains(term)
                || t.Description.Contains(term)
                || t.RequesterName.Contains(term)
                || t.RequesterEmail.Contains(term)
                || (t.Assignee != null && t.Assignee.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var tickets = await query
            .OrderByDescending(t => t.ModifiedAt ?? t.CreatedAt)
            .ThenByDescending(t => t.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var now = clock.UtcNow;
        return new PagedResult<TicketListItemDto>(
            tickets.Select(t => TicketProjection.ListItem(t, now)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetTicketQuery(Guid Id) : IQuery<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.read";
}

internal sealed class GetTicketHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetTicketQuery, TicketDto>
{
    public async Task<TicketDto> Handle(GetTicketQuery request, CancellationToken cancellationToken) =>
        await TicketLoader.DetailAsync(db, request.Id, clock.UtcNow, cancellationToken);
}

public sealed record CreateTicketCommand(
    string Subject,
    string Description,
    string? Category,
    TicketPriority Priority,
    TicketChannel Channel,
    string RequesterName,
    string RequesterEmail,
    string? Assignee) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.create";
}

internal sealed class CreateTicketValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(SupportTicket.MaxSubjectLength);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(SupportTicket.MaxDescriptionLength);
        RuleFor(x => x.Category).MaximumLength(SupportTicket.MaxCategoryLength);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.RequesterName).NotEmpty().MaximumLength(SupportTicket.MaxRequesterNameLength);
        RuleFor(x => x.RequesterEmail).NotEmpty().EmailAddress()
            .MaximumLength(SupportTicket.MaxRequesterEmailLength);
        RuleFor(x => x.Assignee).MaximumLength(SupportTicket.MaxAssigneeLength);
    }
}

internal sealed class CreateTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var number = await TicketNumbers.NextAsync(db, clock, cancellationToken);
        var ticket = SupportTicket.Create(number, request.Subject, request.Description,
            request.Category, request.Priority, request.Channel, request.RequesterName,
            request.RequesterEmail, request.Assignee, now);
        db.Set<SupportTicket>().Add(ticket);
        await db.SaveChangesAsync(cancellationToken);

        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}

public sealed record UpdateTicketCommand(
    Guid Id,
    string Subject,
    string Description,
    string? Category,
    TicketPriority Priority,
    TicketChannel Channel,
    string RequesterName,
    string RequesterEmail,
    string? Assignee) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.update";
}

internal sealed class UpdateTicketValidator : AbstractValidator<UpdateTicketCommand>
{
    public UpdateTicketValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(SupportTicket.MaxSubjectLength);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(SupportTicket.MaxDescriptionLength);
        RuleFor(x => x.Category).MaximumLength(SupportTicket.MaxCategoryLength);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.RequesterName).NotEmpty().MaximumLength(SupportTicket.MaxRequesterNameLength);
        RuleFor(x => x.RequesterEmail).NotEmpty().EmailAddress()
            .MaximumLength(SupportTicket.MaxRequesterEmailLength);
        RuleFor(x => x.Assignee).MaximumLength(SupportTicket.MaxAssigneeLength);
    }
}

internal sealed class UpdateTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(UpdateTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        ticket.Update(request.Subject, request.Description, request.Category, request.Priority,
            request.Channel, request.RequesterName, request.RequesterEmail, request.Assignee, now);
        await db.SaveChangesAsync(cancellationToken);

        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}

public sealed record StartTicketCommand(Guid Id) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.start";
}

internal sealed class StartTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<StartTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(StartTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        ticket.Start(now);
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}

public sealed record PendTicketCommand(Guid Id, string? Reason) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.pend";
}

internal sealed class PendTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<PendTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(PendTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        ticket.Pend(request.Reason);
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, clock.UtcNow, cancellationToken);
    }
}

public sealed record ResumeTicketCommand(Guid Id) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.resume";
}

internal sealed class ResumeTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ResumeTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(ResumeTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        ticket.Resume();
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, clock.UtcNow, cancellationToken);
    }
}

public sealed record ResolveTicketCommand(Guid Id, string? ResolutionSummary)
    : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.resolve";
}

internal sealed class ResolveTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ResolveTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(ResolveTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        ticket.Resolve(now, request.ResolutionSummary);
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}

public sealed record CloseTicketCommand(Guid Id) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.close";
}

internal sealed class CloseTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CloseTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(CloseTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        ticket.Close(now);
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}

public sealed record ReopenTicketCommand(Guid Id) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.reopen";
}

internal sealed class ReopenTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ReopenTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(ReopenTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        ticket.Reopen();
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, clock.UtcNow, cancellationToken);
    }
}

public sealed record CancelTicketCommand(Guid Id, string? Reason) : ICommand<TicketDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.tickets.cancel";
}

internal sealed class CancelTicketHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelTicketCommand, TicketDto>
{
    public async Task<TicketDto> Handle(CancelTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await TicketLoader.LoadAsync(db, request.Id, cancellationToken);
        var now = clock.UtcNow;
        ticket.Cancel(now, request.Reason);
        await db.SaveChangesAsync(cancellationToken);
        return await TicketLoader.DetailAsync(db, ticket, now, cancellationToken);
    }
}
