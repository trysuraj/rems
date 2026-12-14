using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment.Features.Distributions;

public sealed record DistributionLineDto(
    Guid Id,
    Guid CommitmentId,
    string CommitmentNumber,
    string InvestorName,
    decimal Amount);

public sealed record DistributionListItemDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status,
    int LineCount);

public sealed record DistributionDto(
    Guid Id,
    string Number,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    string Currency,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status,
    string? Notes,
    IReadOnlyList<DistributionLineDto> Lines,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? CreatedAt);

internal static class DistributionMappings
{
    public static async Task<DistributionDto> ToDtoAsync(
        IApplicationDbContext db,
        Distribution distribution,
        CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == distribution.InvestmentId, cancellationToken);

        var commitmentIds = distribution.Lines.Select(l => l.CommitmentId).Distinct().ToArray();
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => commitmentIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var investorIds = commitments.Values.Select(c => c.InvestorId).Distinct().ToArray();
        var investors = await db.Set<Investor>().AsNoTracking()
            .Where(i => investorIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);

        var lines = distribution.Lines
            .Select(l =>
            {
                commitments.TryGetValue(l.CommitmentId, out var commitment);
                var investorName = commitment is not null
                    && investors.TryGetValue(commitment.InvestorId, out var name) ? name : "—";
                return new DistributionLineDto(
                    l.Id,
                    l.CommitmentId,
                    commitment?.Number ?? "—",
                    investorName,
                    l.Amount);
            })
            .OrderBy(l => l.InvestorName)
            .ToArray();

        return new DistributionDto(
            distribution.Id,
            distribution.Number,
            distribution.InvestmentId,
            investment?.Number ?? "—",
            investment?.Name ?? "—",
            investment?.Currency ?? "USD",
            distribution.Date,
            distribution.Amount,
            distribution.Type.ToString(),
            distribution.Status.ToString(),
            distribution.Notes,
            lines,
            distribution.ApprovedAt,
            distribution.PaidAt,
            distribution.CreatedAt);
    }
}

public sealed record ListDistributionsQuery(
    string? Search,
    Guid? InvestmentId,
    DistributionStatus? Status,
    DistributionType? Type,
    PageRequest Page) : IQuery<PagedResult<DistributionListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.read";
}

internal sealed class ListDistributionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDistributionsQuery, PagedResult<DistributionListItemDto>>
{
    public async Task<PagedResult<DistributionListItemDto>> Handle(
        ListDistributionsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Distribution>().AsNoTracking().Include(d => d.Lines).AsQueryable();

        if (request.InvestmentId.HasValue) query = query.Where(d => d.InvestmentId == request.InvestmentId.Value);
        if (request.Status.HasValue) query = query.Where(d => d.Status == request.Status.Value);
        if (request.Type.HasValue) query = query.Where(d => d.Type == request.Type.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(d => d.Number.Contains(term)
                || (d.Notes != null && d.Notes.Contains(term))
                || db.Set<InvestmentVehicle>().Any(v => v.Id == d.InvestmentId && v.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var distributions = await query
            .OrderByDescending(d => d.Date)
            .ThenByDescending(d => d.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var investmentIds = distributions.Select(d => d.InvestmentId).Distinct().ToArray();
        var investments = await db.Set<InvestmentVehicle>().AsNoTracking()
            .Where(v => investmentIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        return new PagedResult<DistributionListItemDto>(
            distributions.Select(d => new DistributionListItemDto(
                d.Id,
                d.Number,
                investments.TryGetValue(d.InvestmentId, out var investment) ? investment : "—",
                d.Date,
                d.Amount,
                d.Type.ToString(),
                d.Status.ToString(),
                d.Lines.Count)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetDistributionQuery(Guid Id) : IQuery<DistributionDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.read";
}

internal sealed class GetDistributionHandler(IApplicationDbContext db)
    : IQueryHandler<GetDistributionQuery, DistributionDto>
{
    public async Task<DistributionDto> Handle(
        GetDistributionQuery request,
        CancellationToken cancellationToken)
    {
        var distribution = await db.Set<Distribution>().AsNoTracking()
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Distribution", request.Id);

        return await DistributionMappings.ToDtoAsync(db, distribution, cancellationToken);
    }
}

public sealed record CreateDistributionCommand(
    Guid InvestmentId,
    DateOnly? Date,
    decimal Amount,
    DistributionType Type,
    string? Notes) : ICommand<DistributionDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.create";
}

internal sealed class CreateDistributionValidator : AbstractValidator<CreateDistributionCommand>
{
    public CreateDistributionValidator()
    {
        RuleFor(x => x.InvestmentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateDistributionHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateDistributionCommand, DistributionDto>
{
    public async Task<DistributionDto> Handle(
        CreateDistributionCommand request,
        CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>()
            .FirstOrDefaultAsync(v => v.Id == request.InvestmentId, cancellationToken)
            ?? throw new NotFoundException("Investment", request.InvestmentId);

        if (investment.Status is not (InvestmentStatus.Open or InvestmentStatus.Closed))
            throw new ConflictException(
                "Distributions can only be raised for an open or closed investment.");

        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.InvestmentId == investment.Id && c.Status == CommitmentStatus.Active)
            .Select(c => new { c.Id, c.Amount })
            .ToListAsync(cancellationToken);

        if (commitments.Count == 0)
            throw new ConflictException("This investment has no active commitments to distribute to.");

        var date = request.Date ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var amount = InvestmentMath.Round(request.Amount);

        var allocations = ProRataAllocator.Allocate(
            amount,
            commitments.Select(c => (c.Id, c.Amount)).ToArray());

        var distribution = Distribution.Create(
            await InvestmentNumbers.NextDistributionAsync(db, date, cancellationToken),
            investment.Id,
            date,
            amount,
            request.Type,
            request.Notes);

        distribution.ReplaceLines(allocations.Select(a =>
            DistributionLine.Create(a.CommitmentId, a.Amount)));

        db.Set<Distribution>().Add(distribution);
        await db.SaveChangesAsync(cancellationToken);

        return await DistributionMappings.ToDtoAsync(db, distribution, cancellationToken);
    }
}

public sealed record ApproveDistributionCommand(Guid Id) : ICommand<DistributionDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.approve";
}

internal sealed class ApproveDistributionHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ApproveDistributionCommand, DistributionDto>
{
    public async Task<DistributionDto> Handle(
        ApproveDistributionCommand request,
        CancellationToken cancellationToken)
    {
        var distribution = await db.Set<Distribution>()
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Distribution", request.Id);

        distribution.Approve(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await DistributionMappings.ToDtoAsync(db, distribution, cancellationToken);
    }
}

public sealed record PayDistributionCommand(Guid Id) : ICommand<DistributionDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.pay";
}

internal sealed class PayDistributionHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<PayDistributionCommand, DistributionDto>
{
    public async Task<DistributionDto> Handle(
        PayDistributionCommand request,
        CancellationToken cancellationToken)
    {
        var distribution = await db.Set<Distribution>()
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Distribution", request.Id);

        distribution.Pay(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await DistributionMappings.ToDtoAsync(db, distribution, cancellationToken);
    }
}

public sealed record CancelDistributionCommand(Guid Id) : ICommand<DistributionDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.distributions.create";
}

internal sealed class CancelDistributionHandler(IApplicationDbContext db)
    : ICommandHandler<CancelDistributionCommand, DistributionDto>
{
    public async Task<DistributionDto> Handle(
        CancelDistributionCommand request,
        CancellationToken cancellationToken)
    {
        var distribution = await db.Set<Distribution>()
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Distribution", request.Id);

        distribution.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        return await DistributionMappings.ToDtoAsync(db, distribution, cancellationToken);
    }
}
