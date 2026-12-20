using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.HelpDesk.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.HelpDesk.Features.Csat;

public sealed record CsatResponseDto(
    Guid Id,
    Guid TicketId,
    string TicketNumber,
    string TicketSubject,
    string TicketPriority,
    string TicketStatus,
    int Rating,
    string? Comment,
    string? SubmittedBy,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? CreatedAt);

public sealed record CsatTicketOptionDto(
    Guid Id,
    string Number,
    string Subject,
    string Priority,
    string Status,
    string RequesterName,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt);

internal static class CsatProjection
{
    public static CsatResponseDto Detail(CsatResponse response, SupportTicket ticket) =>
        new(
            response.Id,
            ticket.Id,
            ticket.Number,
            ticket.Subject,
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            response.Rating,
            response.Comment,
            response.SubmittedBy,
            response.SubmittedAt,
            response.CreatedAt);

    public static CsatTicketOptionDto Option(SupportTicket ticket) =>
        new(
            ticket.Id,
            ticket.Number,
            ticket.Subject,
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            ticket.RequesterName,
            ticket.ResolvedAt,
            ticket.ClosedAt);
}

public sealed record ListCsatResponsesQuery(
    string? Search,
    int? Rating,
    PageRequest Page) : IQuery<PagedResult<CsatResponseDto>>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.csat.read";
}

internal sealed class ListCsatResponsesHandler(IApplicationDbContext db)
    : IQueryHandler<ListCsatResponsesQuery, PagedResult<CsatResponseDto>>
{
    public async Task<PagedResult<CsatResponseDto>> Handle(
        ListCsatResponsesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query =
            from response in db.Set<CsatResponse>().AsNoTracking()
            join ticket in db.Set<SupportTicket>().AsNoTracking() on response.TicketId equals ticket.Id
            select new { Response = response, Ticket = ticket };

        if (request.Rating.HasValue) query = query.Where(x => x.Response.Rating == request.Rating.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(x => x.Ticket.Number.Contains(term)
                || x.Ticket.Subject.Contains(term)
                || x.Ticket.RequesterName.Contains(term)
                || (x.Response.Comment != null && x.Response.Comment.Contains(term))
                || (x.Response.SubmittedBy != null && x.Response.SubmittedBy.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(x => x.Response.SubmittedAt)
            .ThenByDescending(x => x.Ticket.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CsatResponseDto>(
            rows.Select(x => CsatProjection.Detail(x.Response, x.Ticket)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record ListCsatEligibleTicketsQuery : IQuery<IReadOnlyList<CsatTicketOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.csat.record";
}

internal sealed class ListCsatEligibleTicketsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCsatEligibleTicketsQuery, IReadOnlyList<CsatTicketOptionDto>>
{
    public async Task<IReadOnlyList<CsatTicketOptionDto>> Handle(
        ListCsatEligibleTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var responded = db.Set<CsatResponse>().AsNoTracking().Select(c => c.TicketId);
        var tickets = await db.Set<SupportTicket>().AsNoTracking()
            .Where(t => (t.Status == TicketStatus.Resolved || t.Status == TicketStatus.Closed)
                && !responded.Contains(t.Id))
            .OrderByDescending(t => t.ModifiedAt ?? t.CreatedAt)
            .ThenByDescending(t => t.Number)
            .Take(100)
            .ToListAsync(cancellationToken);

        return tickets.Select(CsatProjection.Option).ToArray();
    }
}

public sealed record RecordCsatCommand(
    Guid TicketId,
    int Rating,
    string? Comment,
    string? SubmittedBy) : ICommand<CsatResponseDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.csat.record";
}

internal sealed class RecordCsatValidator : AbstractValidator<RecordCsatCommand>
{
    public RecordCsatValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(CsatResponse.MaxCommentLength);
        RuleFor(x => x.SubmittedBy).MaximumLength(CsatResponse.MaxSubmittedByLength);
    }
}

internal sealed class RecordCsatHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RecordCsatCommand, CsatResponseDto>
{
    public async Task<CsatResponseDto> Handle(
        RecordCsatCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await db.Set<SupportTicket>().AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Support ticket", request.TicketId);

        if (await db.Set<CsatResponse>().AsNoTracking()
                .AnyAsync(c => c.TicketId == request.TicketId, cancellationToken))
            throw new ConflictException("Feedback has already been recorded for this ticket.");

        var response = CsatResponse.Record(ticket, request.Rating, request.Comment,
            request.SubmittedBy, clock.UtcNow);
        db.Set<CsatResponse>().Add(response);
        await db.SaveChangesAsync(cancellationToken);

        return CsatProjection.Detail(response, ticket);
    }
}
