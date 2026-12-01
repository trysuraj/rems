using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Customers.Features.Interactions;

public sealed record InteractionDto(
    Guid Id,
    Guid CustomerId,
    string Channel,
    string Direction,
    string Subject,
    string? Notes,
    string? Outcome,
    int? DurationMinutes,
    DateTimeOffset OccurredAt,
    DateTimeOffset? FollowUpAt,
    Guid? OwnerUserId,
    DateTimeOffset CreatedAt);

public sealed record ListInteractionsQuery(Guid CustomerId, PageRequest Page)
    : IQuery<PagedResult<InteractionDto>>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.interactions.read";
}

internal sealed class ListInteractionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListInteractionsQuery, PagedResult<InteractionDto>>
{
    public async Task<PagedResult<InteractionDto>> Handle(ListInteractionsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<CustomerInteraction>().AsNoTracking()
            .Where(i => i.CustomerId == request.CustomerId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(i => i.OccurredAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(i => new InteractionDto(
                i.Id, i.CustomerId, i.Channel.ToString(), i.Direction.ToString(), i.Subject,
                i.Notes, i.Outcome, i.DurationMinutes, i.OccurredAt, i.FollowUpAt, i.OwnerUserId, i.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<InteractionDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record LogInteractionCommand(
    Guid CustomerId,
    InteractionChannel Channel,
    InteractionDirection Direction,
    string Subject,
    string? Notes,
    string? Outcome,
    int? DurationMinutes,
    DateTimeOffset OccurredAt,
    DateTimeOffset? FollowUpAt) : ICommand<InteractionDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.interactions.create";
}

internal sealed class LogInteractionValidator : AbstractValidator<LogInteractionCommand>
{
    public LogInteractionValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Outcome).MaximumLength(500);
        RuleFor(x => x.DurationMinutes).GreaterThanOrEqualTo(0).When(x => x.DurationMinutes.HasValue);
    }
}

internal sealed class LogInteractionHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<LogInteractionCommand, InteractionDto>
{
    public async Task<InteractionDto> Handle(LogInteractionCommand request, CancellationToken cancellationToken)
    {
        var exists = await db.Set<Customer>().AnyAsync(c => c.Id == request.CustomerId, cancellationToken);
        if (!exists) throw new NotFoundException("Customer", request.CustomerId);

        var interaction = CustomerInteraction.Log(
            request.CustomerId,
            request.Channel,
            request.Direction,
            request.Subject,
            request.Notes,
            request.Outcome,
            request.DurationMinutes,
            request.OccurredAt,
            currentUser.UserId,
            request.FollowUpAt);

        db.Set<CustomerInteraction>().Add(interaction);
        await db.SaveChangesAsync(cancellationToken);

        return interaction.ToDto();
    }
}

internal static class InteractionMapping
{
    public static InteractionDto ToDto(this CustomerInteraction interaction) => new(
        interaction.Id,
        interaction.CustomerId,
        interaction.Channel.ToString(),
        interaction.Direction.ToString(),
        interaction.Subject,
        interaction.Notes,
        interaction.Outcome,
        interaction.DurationMinutes,
        interaction.OccurredAt,
        interaction.FollowUpAt,
        interaction.OwnerUserId,
        interaction.CreatedAt);
}
