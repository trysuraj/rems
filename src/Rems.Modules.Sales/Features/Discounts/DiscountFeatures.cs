using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.Modules.Sales.Features.Shared;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales.Features.Discounts;

public sealed record DiscountRequestDto(
    Guid Id,
    Guid? QuoteId,
    Guid? ContractId,
    string Type,
    decimal Value,
    string Reason,
    string Status,
    Guid? RequestedBy,
    string? RequesterName,
    DateTimeOffset RequestedAt,
    Guid? DecidedBy,
    string? DeciderName,
    DateTimeOffset? DecidedAt,
    string? DecisionNotes);

internal static class DiscountMappings
{
    public static DiscountRequestDto ToDto(DiscountRequest request, SalesLookup lookup) => new(
        request.Id,
        request.QuoteId,
        request.ContractId,
        request.Type.ToString(),
        request.Value,
        request.Reason,
        request.Status.ToString(),
        request.RequestedBy,
        lookup.UserName(request.RequestedBy),
        request.RequestedAt,
        request.DecidedBy,
        lookup.UserName(request.DecidedBy),
        request.DecidedAt,
        request.DecisionNotes);
}

public sealed record ListDiscountRequestsQuery(
    DiscountRequestStatus? Status,
    PageRequest Page) : IQuery<PagedResult<DiscountRequestDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.discounts.read";
}

internal sealed class ListDiscountRequestsHandler(IApplicationDbContext db, SalesDirectory directory)
    : IQueryHandler<ListDiscountRequestsQuery, PagedResult<DiscountRequestDto>>
{
    public async Task<PagedResult<DiscountRequestDto>> Handle(ListDiscountRequestsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<DiscountRequest>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(d => d.Status == request.Status.Value);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(d => d.RequestedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var lookup = await directory.ResolveAsync(
            [],
            [],
            [],
            rows.Where(r => r.RequestedBy.HasValue).Select(r => r.RequestedBy!.Value)
                .Concat(rows.Where(r => r.DecidedBy.HasValue).Select(r => r.DecidedBy!.Value)),
            cancellationToken);

        return new PagedResult<DiscountRequestDto>(
            rows.Select(r => DiscountMappings.ToDto(r, lookup)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record CreateDiscountRequestCommand(
    Guid? QuoteId,
    Guid? ContractId,
    DiscountRequestType Type,
    decimal Value,
    string Reason) : ICommand<DiscountRequestDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.discounts.request";
}

internal sealed class CreateDiscountRequestValidator : AbstractValidator<CreateDiscountRequestCommand>
{
    public CreateDiscountRequestValidator()
    {
        RuleFor(x => x.Value).GreaterThan(0);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class CreateDiscountRequestHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<CreateDiscountRequestCommand, DiscountRequestDto>
{
    public async Task<DiscountRequestDto> Handle(CreateDiscountRequestCommand request, CancellationToken cancellationToken)
    {
        if (request.QuoteId is { } quoteId &&
            !await db.Set<Quote>().AnyAsync(q => q.Id == quoteId, cancellationToken))
            throw new NotFoundException("Quote", quoteId);
        if (request.ContractId is { } contractId &&
            !await db.Set<Contract>().AnyAsync(c => c.Id == contractId, cancellationToken))
            throw new NotFoundException("Contract", contractId);

        var entity = DiscountRequest.Create(
            request.QuoteId,
            request.ContractId,
            request.Type,
            request.Value,
            request.Reason,
            currentUser.UserId,
            clock.UtcNow);

        db.Set<DiscountRequest>().Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        var lookup = await directory.ResolveAsync([], [], [], [entity.RequestedBy ?? Guid.Empty], cancellationToken);
        return DiscountMappings.ToDto(entity, lookup);
    }
}

public sealed record ApproveDiscountRequestCommand(Guid Id, string? Notes)
    : ICommand<DiscountRequestDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.discounts.approve";
}

internal sealed class ApproveDiscountRequestHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<ApproveDiscountRequestCommand, DiscountRequestDto>
{
    public async Task<DiscountRequestDto> Handle(ApproveDiscountRequestCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.Set<DiscountRequest>()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Discount request", request.Id);

        entity.Approve(currentUser.UserId, request.Notes, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var lookup = await directory.ResolveAsync(
            [], [], [],
            new[] { entity.RequestedBy ?? Guid.Empty, entity.DecidedBy ?? Guid.Empty },
            cancellationToken);
        return DiscountMappings.ToDto(entity, lookup);
    }
}

public sealed record RejectDiscountRequestCommand(Guid Id, string? Notes)
    : ICommand<DiscountRequestDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.discounts.reject";
}

internal sealed class RejectDiscountRequestHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<RejectDiscountRequestCommand, DiscountRequestDto>
{
    public async Task<DiscountRequestDto> Handle(RejectDiscountRequestCommand request, CancellationToken cancellationToken)
    {
        var entity = await db.Set<DiscountRequest>()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Discount request", request.Id);

        entity.Reject(currentUser.UserId, request.Notes, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var lookup = await directory.ResolveAsync(
            [], [], [],
            new[] { entity.RequestedBy ?? Guid.Empty, entity.DecidedBy ?? Guid.Empty },
            cancellationToken);
        return DiscountMappings.ToDto(entity, lookup);
    }
}
