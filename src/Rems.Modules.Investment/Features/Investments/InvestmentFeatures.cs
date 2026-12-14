using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment.Features.Investments;

public sealed record InvestmentDto(
    Guid Id,
    string Number,
    string Name,
    string AssetClass,
    decimal TargetAmount,
    string Currency,
    string Status,
    DateOnly? OpenDate,
    DateOnly? CloseDate,
    string? Notes,
    decimal CommittedCapital,
    decimal RemainingTarget,
    int CommitmentCount,
    decimal CalledCapital,
    decimal DistributedCapital,
    DateTimeOffset? CreatedAt);

public sealed record InvestmentListItemDto(
    Guid Id,
    string Number,
    string Name,
    string AssetClass,
    decimal TargetAmount,
    decimal CommittedCapital,
    decimal RemainingTarget,
    string Currency,
    string Status,
    int CommitmentCount);

public sealed record InvestmentOptionDto(
    Guid Id,
    string Number,
    string Name,
    string Status,
    decimal TargetAmount,
    decimal CommittedCapital);

internal static class InvestmentMappings
{
    public static async Task<(decimal Committed, int Count, decimal Called, decimal Distributed)> AggregateAsync(
        IApplicationDbContext db,
        Guid investmentId,
        CancellationToken cancellationToken)
    {
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.InvestmentId == investmentId)
            .Select(c => new { c.Status, c.Amount })
            .ToListAsync(cancellationToken);

        var committed = InvestmentMath.Round(commitments
            .Where(c => c.Status == CommitmentStatus.Active)
            .Sum(c => c.Amount));

        var called = await db.Set<CapitalCall>().AsNoTracking()
            .Where(c => c.InvestmentId == investmentId
                && (c.Status == CallStatus.Issued || c.Status == CallStatus.Settled))
            .SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0m;

        var distributed = await db.Set<Distribution>().AsNoTracking()
            .Where(d => d.InvestmentId == investmentId && d.Status == DistributionStatus.Paid)
            .SumAsync(d => (decimal?)d.Amount, cancellationToken) ?? 0m;

        return (
            committed,
            commitments.Count,
            InvestmentMath.Round(called),
            InvestmentMath.Round(distributed));
    }
}

public sealed record ListInvestmentsQuery(
    string? Search,
    InvestmentStatus? Status,
    PageRequest Page) : IQuery<PagedResult<InvestmentListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investments.read";
}

internal sealed class ListInvestmentsHandler(IApplicationDbContext db)
    : IQueryHandler<ListInvestmentsQuery, PagedResult<InvestmentListItemDto>>
{
    public async Task<PagedResult<InvestmentListItemDto>> Handle(
        ListInvestmentsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<InvestmentVehicle>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(v => v.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(v => v.Number.Contains(term) || v.Name.Contains(term)
                || v.AssetClass.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var investments = await query
            .OrderByDescending(v => v.CreatedAt)
            .ThenBy(v => v.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var investmentIds = investments.Select(v => v.Id).ToArray();
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => investmentIds.Contains(c.InvestmentId))
            .Select(c => new { c.InvestmentId, c.Status, c.Amount })
            .ToListAsync(cancellationToken);

        var grouped = commitments.GroupBy(c => c.InvestmentId)
            .ToDictionary(g => g.Key, g => (
                Count: g.Count(),
                Committed: InvestmentMath.Round(g.Where(c => c.Status == CommitmentStatus.Active)
                    .Sum(c => c.Amount))));

        return new PagedResult<InvestmentListItemDto>(
            investments.Select(v =>
            {
                grouped.TryGetValue(v.Id, out var aggregate);
                return new InvestmentListItemDto(
                    v.Id,
                    v.Number,
                    v.Name,
                    v.AssetClass,
                    v.TargetAmount,
                    aggregate.Committed,
                    InvestmentMath.Round(v.TargetAmount - aggregate.Committed),
                    v.Currency,
                    v.Status.ToString(),
                    aggregate.Count);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record InvestmentOptionsQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<InvestmentOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investments.read";
}

internal sealed class InvestmentOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<InvestmentOptionsQuery, IReadOnlyList<InvestmentOptionDto>>
{
    public async Task<IReadOnlyList<InvestmentOptionDto>> Handle(
        InvestmentOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<InvestmentVehicle>().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(v => v.Number.Contains(term) || v.Name.Contains(term));
        }

        var investments = await query
            .OrderBy(v => v.Name)
            .Take(Math.Clamp(request.Limit, 1, 300))
            .ToListAsync(cancellationToken);

        var investmentIds = investments.Select(v => v.Id).ToArray();
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => investmentIds.Contains(c.InvestmentId) && c.Status == CommitmentStatus.Active)
            .GroupBy(c => c.InvestmentId)
            .Select(g => new { InvestmentId = g.Key, Committed = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.InvestmentId, x => x.Committed, cancellationToken);

        return investments.Select(v => new InvestmentOptionDto(
            v.Id,
            v.Number,
            v.Name,
            v.Status.ToString(),
            v.TargetAmount,
            InvestmentMath.Round(commitments.TryGetValue(v.Id, out var committed) ? committed : 0m)))
            .ToArray();
    }
}

public sealed record GetInvestmentQuery(Guid Id) : IQuery<InvestmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investments.read";
}

internal sealed class GetInvestmentHandler(IApplicationDbContext db)
    : IQueryHandler<GetInvestmentQuery, InvestmentDto>
{
    public async Task<InvestmentDto> Handle(GetInvestmentQuery request, CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Investment", request.Id);

        var aggregate = await InvestmentMappings.AggregateAsync(db, investment.Id, cancellationToken);

        return new InvestmentDto(
            investment.Id,
            investment.Number,
            investment.Name,
            investment.AssetClass,
            investment.TargetAmount,
            investment.Currency,
            investment.Status.ToString(),
            investment.OpenDate,
            investment.CloseDate,
            investment.Notes,
            aggregate.Committed,
            InvestmentMath.Round(investment.TargetAmount - aggregate.Committed),
            aggregate.Count,
            aggregate.Called,
            aggregate.Distributed,
            investment.CreatedAt);
    }
}

public sealed record CreateInvestmentCommand(
    string Name,
    string AssetClass,
    decimal TargetAmount,
    string? Currency,
    DateOnly? OpenDate,
    string? Notes) : ICommand<InvestmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investments.create";
}

internal sealed class CreateInvestmentValidator : AbstractValidator<CreateInvestmentCommand>
{
    public CreateInvestmentValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AssetClass).MaximumLength(80);
        RuleFor(x => x.TargetAmount).GreaterThan(0);
        RuleFor(x => x.Currency).MaximumLength(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateInvestmentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateInvestmentCommand, InvestmentDto>
{
    public async Task<InvestmentDto> Handle(
        CreateInvestmentCommand request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var openDate = request.OpenDate ?? today;
        var number = await InvestmentNumbers.NextInvestmentAsync(db, openDate, cancellationToken);

        var investment = InvestmentVehicle.Create(
            number,
            request.Name,
            request.AssetClass,
            request.TargetAmount,
            request.Currency ?? "USD",
            openDate,
            request.Notes);

        db.Set<InvestmentVehicle>().Add(investment);
        await db.SaveChangesAsync(cancellationToken);

        return new InvestmentDto(
            investment.Id,
            investment.Number,
            investment.Name,
            investment.AssetClass,
            investment.TargetAmount,
            investment.Currency,
            investment.Status.ToString(),
            investment.OpenDate,
            investment.CloseDate,
            investment.Notes,
            0m,
            investment.TargetAmount,
            0,
            0m,
            0m,
            investment.CreatedAt);
    }
}

public sealed record UpdateInvestmentCommand(
    Guid Id,
    string Name,
    string AssetClass,
    decimal TargetAmount,
    string? Currency,
    DateOnly? OpenDate,
    DateOnly? CloseDate,
    InvestmentStatus Status,
    string? Notes) : ICommand<InvestmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investments.update";
}

internal sealed class UpdateInvestmentValidator : AbstractValidator<UpdateInvestmentCommand>
{
    public UpdateInvestmentValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AssetClass).MaximumLength(80);
        RuleFor(x => x.TargetAmount).GreaterThan(0);
        RuleFor(x => x.Currency).MaximumLength(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateInvestmentHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateInvestmentCommand, InvestmentDto>
{
    public async Task<InvestmentDto> Handle(
        UpdateInvestmentCommand request,
        CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>()
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Investment", request.Id);

        investment.Update(
            request.Name,
            request.AssetClass,
            request.TargetAmount,
            request.Currency ?? "USD",
            request.OpenDate,
            request.CloseDate,
            request.Status,
            request.Notes);

        await db.SaveChangesAsync(cancellationToken);

        var aggregate = await InvestmentMappings.AggregateAsync(db, investment.Id, cancellationToken);

        return new InvestmentDto(
            investment.Id,
            investment.Number,
            investment.Name,
            investment.AssetClass,
            investment.TargetAmount,
            investment.Currency,
            investment.Status.ToString(),
            investment.OpenDate,
            investment.CloseDate,
            investment.Notes,
            aggregate.Committed,
            InvestmentMath.Round(investment.TargetAmount - aggregate.Committed),
            aggregate.Count,
            aggregate.Called,
            aggregate.Distributed,
            investment.CreatedAt);
    }
}
