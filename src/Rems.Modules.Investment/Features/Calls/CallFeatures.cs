using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment.Features.Calls;

public sealed record CallLineDto(
    Guid Id,
    Guid CommitmentId,
    string CommitmentNumber,
    string InvestorName,
    decimal Amount);

public sealed record CallListItemDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    DateOnly DueDate,
    decimal Amount,
    string Status,
    int LineCount);

public sealed record CallDto(
    Guid Id,
    string Number,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    string Currency,
    DateOnly Date,
    DateOnly DueDate,
    decimal Amount,
    string? Purpose,
    string Status,
    string? Notes,
    IReadOnlyList<CallLineDto> Lines,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? SettledAt,
    DateTimeOffset? CreatedAt);

internal static class CallMappings
{
    public static async Task<CallDto> ToDtoAsync(
        IApplicationDbContext db,
        CapitalCall call,
        CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == call.InvestmentId, cancellationToken);

        var commitmentIds = call.Lines.Select(l => l.CommitmentId).Distinct().ToArray();
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => commitmentIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var investorIds = commitments.Values.Select(c => c.InvestorId).Distinct().ToArray();
        var investors = await db.Set<Investor>().AsNoTracking()
            .Where(i => investorIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);

        var lines = call.Lines
            .Select(l =>
            {
                commitments.TryGetValue(l.CommitmentId, out var commitment);
                var investorName = commitment is not null
                    && investors.TryGetValue(commitment.InvestorId, out var name) ? name : "—";
                return new CallLineDto(
                    l.Id,
                    l.CommitmentId,
                    commitment?.Number ?? "—",
                    investorName,
                    l.Amount);
            })
            .OrderBy(l => l.InvestorName)
            .ToArray();

        return new CallDto(
            call.Id,
            call.Number,
            call.InvestmentId,
            investment?.Number ?? "—",
            investment?.Name ?? "—",
            investment?.Currency ?? "USD",
            call.Date,
            call.DueDate,
            call.Amount,
            call.Purpose,
            call.Status.ToString(),
            call.Notes,
            lines,
            call.IssuedAt,
            call.SettledAt,
            call.CreatedAt);
    }
}

public sealed record ListCallsQuery(
    string? Search,
    Guid? InvestmentId,
    CallStatus? Status,
    PageRequest Page) : IQuery<PagedResult<CallListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.read";
}

internal sealed class ListCallsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCallsQuery, PagedResult<CallListItemDto>>
{
    public async Task<PagedResult<CallListItemDto>> Handle(
        ListCallsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<CapitalCall>().AsNoTracking().Include(c => c.Lines).AsQueryable();

        if (request.InvestmentId.HasValue) query = query.Where(c => c.InvestmentId == request.InvestmentId.Value);
        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(term)
                || (c.Purpose != null && c.Purpose.Contains(term))
                || db.Set<InvestmentVehicle>().Any(v => v.Id == c.InvestmentId && v.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var calls = await query
            .OrderByDescending(c => c.Date)
            .ThenByDescending(c => c.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var investmentIds = calls.Select(c => c.InvestmentId).Distinct().ToArray();
        var investments = await db.Set<InvestmentVehicle>().AsNoTracking()
            .Where(v => investmentIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        return new PagedResult<CallListItemDto>(
            calls.Select(c => new CallListItemDto(
                c.Id,
                c.Number,
                investments.TryGetValue(c.InvestmentId, out var investment) ? investment : "—",
                c.Date,
                c.DueDate,
                c.Amount,
                c.Status.ToString(),
                c.Lines.Count)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetCallQuery(Guid Id) : IQuery<CallDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.read";
}

internal sealed class GetCallHandler(IApplicationDbContext db)
    : IQueryHandler<GetCallQuery, CallDto>
{
    public async Task<CallDto> Handle(GetCallQuery request, CancellationToken cancellationToken)
    {
        var call = await db.Set<CapitalCall>().AsNoTracking()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Capital call", request.Id);

        return await CallMappings.ToDtoAsync(db, call, cancellationToken);
    }
}

public sealed record CreateCallCommand(
    Guid InvestmentId,
    DateOnly? Date,
    DateOnly? DueDate,
    decimal Amount,
    string? Purpose,
    string? Notes) : ICommand<CallDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.create";
}

internal sealed class CreateCallValidator : AbstractValidator<CreateCallCommand>
{
    public CreateCallValidator()
    {
        RuleFor(x => x.InvestmentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Purpose).MaximumLength(300);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateCallHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateCallCommand, CallDto>
{
    public async Task<CallDto> Handle(CreateCallCommand request, CancellationToken cancellationToken)
    {
        var investment = await db.Set<InvestmentVehicle>()
            .FirstOrDefaultAsync(v => v.Id == request.InvestmentId, cancellationToken)
            ?? throw new NotFoundException("Investment", request.InvestmentId);

        if (investment.Status != InvestmentStatus.Open)
            throw new ConflictException("Capital calls can only be raised while the investment is open.");

        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.InvestmentId == investment.Id && c.Status == CommitmentStatus.Active)
            .Select(c => new { c.Id, c.Amount })
            .ToListAsync(cancellationToken);

        if (commitments.Count == 0)
            throw new ConflictException("This investment has no active commitments to call against.");

        var date = request.Date ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var dueDate = request.DueDate ?? date.AddDays(30);
        var amount = InvestmentMath.Round(request.Amount);

        var allocations = ProRataAllocator.Allocate(
            amount,
            commitments.Select(c => (c.Id, c.Amount)).ToArray());

        var call = CapitalCall.Create(
            await InvestmentNumbers.NextCallAsync(db, date, cancellationToken),
            investment.Id,
            date,
            dueDate,
            amount,
            request.Purpose,
            request.Notes);

        call.ReplaceLines(allocations.Select(a => CapitalCallLine.Create(a.CommitmentId, a.Amount)));

        db.Set<CapitalCall>().Add(call);
        await db.SaveChangesAsync(cancellationToken);

        return await CallMappings.ToDtoAsync(db, call, cancellationToken);
    }
}

public sealed record IssueCallCommand(Guid Id) : ICommand<CallDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.issue";
}

internal sealed class IssueCallHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<IssueCallCommand, CallDto>
{
    public async Task<CallDto> Handle(IssueCallCommand request, CancellationToken cancellationToken)
    {
        var call = await db.Set<CapitalCall>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Capital call", request.Id);

        call.Issue(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await CallMappings.ToDtoAsync(db, call, cancellationToken);
    }
}

public sealed record SettleCallCommand(Guid Id) : ICommand<CallDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.settle";
}

internal sealed class SettleCallHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<SettleCallCommand, CallDto>
{
    public async Task<CallDto> Handle(SettleCallCommand request, CancellationToken cancellationToken)
    {
        var call = await db.Set<CapitalCall>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Capital call", request.Id);

        call.Settle(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await CallMappings.ToDtoAsync(db, call, cancellationToken);
    }
}

public sealed record CancelCallCommand(Guid Id) : ICommand<CallDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.calls.create";
}

internal sealed class CancelCallHandler(IApplicationDbContext db)
    : ICommandHandler<CancelCallCommand, CallDto>
{
    public async Task<CallDto> Handle(CancelCallCommand request, CancellationToken cancellationToken)
    {
        var call = await db.Set<CapitalCall>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Capital call", request.Id);

        call.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        return await CallMappings.ToDtoAsync(db, call, cancellationToken);
    }
}
