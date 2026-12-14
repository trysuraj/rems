using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment.Features.Commitments;

public sealed record CommitmentDto(
    Guid Id,
    string Number,
    Guid InvestorId,
    string InvestorNumber,
    string InvestorName,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    decimal Amount,
    DateOnly CommittedOn,
    string Status,
    string? Notes,
    decimal CalledAmount,
    decimal DistributedAmount,
    DateTimeOffset? CreatedAt);

public sealed record CommitmentListItemDto(
    Guid Id,
    string Number,
    string InvestorName,
    string InvestmentName,
    decimal Amount,
    DateOnly CommittedOn,
    string Status);

internal static class CommitmentMappings
{
    public static async Task<(decimal Called, decimal Distributed)> AggregateAsync(
        IApplicationDbContext db,
        Guid commitmentId,
        CancellationToken cancellationToken)
    {
        var called = await (from line in db.Set<CapitalCallLine>().AsNoTracking()
                            join call in db.Set<CapitalCall>().AsNoTracking()
                                on line.CapitalCallId equals call.Id
                            where line.CommitmentId == commitmentId
                                && (call.Status == CallStatus.Issued || call.Status == CallStatus.Settled)
                            select (decimal?)line.Amount)
            .SumAsync(cancellationToken) ?? 0m;

        var distributed = await (from line in db.Set<DistributionLine>().AsNoTracking()
                                 join distribution in db.Set<Distribution>().AsNoTracking()
                                     on line.DistributionId equals distribution.Id
                                 where line.CommitmentId == commitmentId
                                     && distribution.Status == DistributionStatus.Paid
                                 select (decimal?)line.Amount)
            .SumAsync(cancellationToken) ?? 0m;

        return (InvestmentMath.Round(called), InvestmentMath.Round(distributed));
    }

    public static async Task<CommitmentDto> ToDtoAsync(
        IApplicationDbContext db,
        Commitment commitment,
        CancellationToken cancellationToken)
    {
        var investor = await db.Set<Investor>().AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == commitment.InvestorId, cancellationToken);
        var investment = await db.Set<InvestmentVehicle>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == commitment.InvestmentId, cancellationToken);
        var aggregate = await AggregateAsync(db, commitment.Id, cancellationToken);

        return new CommitmentDto(
            commitment.Id,
            commitment.Number,
            commitment.InvestorId,
            investor?.Number ?? "—",
            investor?.Name ?? "—",
            commitment.InvestmentId,
            investment?.Number ?? "—",
            investment?.Name ?? "—",
            commitment.Amount,
            commitment.CommittedOn,
            commitment.Status.ToString(),
            commitment.Notes,
            aggregate.Called,
            aggregate.Distributed,
            commitment.CreatedAt);
    }
}

public sealed record ListCommitmentsQuery(
    string? Search,
    Guid? InvestmentId,
    Guid? InvestorId,
    CommitmentStatus? Status,
    PageRequest Page) : IQuery<PagedResult<CommitmentListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.commitments.read";
}

internal sealed class ListCommitmentsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCommitmentsQuery, PagedResult<CommitmentListItemDto>>
{
    public async Task<PagedResult<CommitmentListItemDto>> Handle(
        ListCommitmentsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Commitment>().AsNoTracking();

        if (request.InvestmentId.HasValue) query = query.Where(c => c.InvestmentId == request.InvestmentId.Value);
        if (request.InvestorId.HasValue) query = query.Where(c => c.InvestorId == request.InvestorId.Value);
        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(term)
                || db.Set<Investor>().Any(i => i.Id == c.InvestorId && i.Name.Contains(term))
                || db.Set<InvestmentVehicle>().Any(v => v.Id == c.InvestmentId && v.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var commitments = await query
            .OrderByDescending(c => c.CommittedOn)
            .ThenByDescending(c => c.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var investorIds = commitments.Select(c => c.InvestorId).Distinct().ToArray();
        var investmentIds = commitments.Select(c => c.InvestmentId).Distinct().ToArray();

        var investors = await db.Set<Investor>().AsNoTracking()
            .Where(i => investorIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);
        var investments = await db.Set<InvestmentVehicle>().AsNoTracking()
            .Where(v => investmentIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        return new PagedResult<CommitmentListItemDto>(
            commitments.Select(c => new CommitmentListItemDto(
                c.Id,
                c.Number,
                investors.TryGetValue(c.InvestorId, out var investor) ? investor : "—",
                investments.TryGetValue(c.InvestmentId, out var investment) ? investment : "—",
                c.Amount,
                c.CommittedOn,
                c.Status.ToString())).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetCommitmentQuery(Guid Id) : IQuery<CommitmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.commitments.read";
}

internal sealed class GetCommitmentHandler(IApplicationDbContext db)
    : IQueryHandler<GetCommitmentQuery, CommitmentDto>
{
    public async Task<CommitmentDto> Handle(GetCommitmentQuery request, CancellationToken cancellationToken)
    {
        var commitment = await db.Set<Commitment>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Commitment", request.Id);

        return await CommitmentMappings.ToDtoAsync(db, commitment, cancellationToken);
    }
}

public sealed record CreateCommitmentCommand(
    Guid InvestorId,
    Guid InvestmentId,
    decimal Amount,
    DateOnly? CommittedOn,
    string? Notes) : ICommand<CommitmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.commitments.create";
}

internal sealed class CreateCommitmentValidator : AbstractValidator<CreateCommitmentCommand>
{
    public CreateCommitmentValidator()
    {
        RuleFor(x => x.InvestorId).NotEmpty();
        RuleFor(x => x.InvestmentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateCommitmentHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateCommitmentCommand, CommitmentDto>
{
    public async Task<CommitmentDto> Handle(
        CreateCommitmentCommand request,
        CancellationToken cancellationToken)
    {
        var investor = await db.Set<Investor>()
            .FirstOrDefaultAsync(i => i.Id == request.InvestorId, cancellationToken)
            ?? throw new NotFoundException("Investor", request.InvestorId);

        if (investor.Status != InvestorStatus.Active)
            throw new ConflictException("Commitments require an active investor.");

        var investment = await db.Set<InvestmentVehicle>()
            .FirstOrDefaultAsync(v => v.Id == request.InvestmentId, cancellationToken)
            ?? throw new NotFoundException("Investment", request.InvestmentId);

        if (investment.Status != InvestmentStatus.Open)
            throw new ConflictException("Commitments can only be created for an open investment.");

        var committed = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.InvestmentId == investment.Id && c.Status == CommitmentStatus.Active)
            .SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0m;

        var amount = InvestmentMath.Round(request.Amount);
        if (InvestmentMath.Round(committed + amount) > investment.TargetAmount)
        {
            var remaining = InvestmentMath.Round(investment.TargetAmount - committed);
            throw new ConflictException(
                $"The commitment exceeds the remaining target of {remaining:N2} {investment.Currency}.");
        }

        var committedOn = request.CommittedOn ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var commitment = Commitment.Create(
            await InvestmentNumbers.NextCommitmentAsync(db, committedOn, cancellationToken),
            investor.Id,
            investment.Id,
            amount,
            committedOn,
            request.Notes);

        db.Set<Commitment>().Add(commitment);
        await db.SaveChangesAsync(cancellationToken);

        return await CommitmentMappings.ToDtoAsync(db, commitment, cancellationToken);
    }
}

public sealed record WithdrawCommitmentCommand(Guid Id) : ICommand<CommitmentDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.commitments.withdraw";
}

internal sealed class WithdrawCommitmentHandler(IApplicationDbContext db)
    : ICommandHandler<WithdrawCommitmentCommand, CommitmentDto>
{
    public async Task<CommitmentDto> Handle(
        WithdrawCommitmentCommand request,
        CancellationToken cancellationToken)
    {
        var commitment = await db.Set<Commitment>()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Commitment", request.Id);

        commitment.Withdraw();
        await db.SaveChangesAsync(cancellationToken);

        return await CommitmentMappings.ToDtoAsync(db, commitment, cancellationToken);
    }
}
