using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Investment.Features.Reports;

public sealed record InvestmentChartPointDto(string Label, decimal Value);

public sealed record RecentCallDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Status);

public sealed record RecentDistributionDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status);

public sealed record InvestmentDashboardDto(
    decimal TotalCommitted,
    decimal CapitalCalled,
    decimal DistributionsPaid,
    int ActiveInvestors,
    int OpenInvestments,
    IReadOnlyList<InvestmentChartPointDto> CommitmentsByInvestment,
    IReadOnlyList<InvestmentChartPointDto> CallsByMonth,
    IReadOnlyList<RecentCallDto> RecentCalls,
    IReadOnlyList<RecentDistributionDto> RecentDistributions);

public sealed record GetInvestmentDashboardQuery
    : IQuery<InvestmentDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.dashboard.read";
}

internal sealed class GetInvestmentDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetInvestmentDashboardQuery, InvestmentDashboardDto>
{
    public async Task<InvestmentDashboardDto> Handle(
        GetInvestmentDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var sixMonthStart = monthStart.AddMonths(-5);

        var activeCommitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.Status == CommitmentStatus.Active)
            .Select(c => new { c.InvestmentId, c.Amount })
            .ToListAsync(cancellationToken);

        var totalCommitted = InvestmentMath.Round(activeCommitments.Sum(c => c.Amount));

        var capitalCalled = InvestmentMath.Round(await db.Set<CapitalCall>().AsNoTracking()
            .Where(c => c.Status == CallStatus.Issued || c.Status == CallStatus.Settled)
            .SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0m);

        var distributionsPaid = InvestmentMath.Round(await db.Set<Distribution>().AsNoTracking()
            .Where(d => d.Status == DistributionStatus.Paid)
            .SumAsync(d => (decimal?)d.Amount, cancellationToken) ?? 0m);

        var activeInvestors = await db.Set<Investor>().AsNoTracking()
            .CountAsync(i => i.Status == InvestorStatus.Active, cancellationToken);

        var openInvestments = await db.Set<InvestmentVehicle>().AsNoTracking()
            .CountAsync(v => v.Status == InvestmentStatus.Open, cancellationToken);

        var investments = await db.Set<InvestmentVehicle>().AsNoTracking()
            .ToDictionaryAsync(v => v.Id, v => v.Name, cancellationToken);

        var byInvestment = activeCommitments
            .GroupBy(c => c.InvestmentId)
            .Select(g => new InvestmentChartPointDto(
                investments.TryGetValue(g.Key, out var name) ? name : "—",
                InvestmentMath.Round(g.Sum(x => x.Amount))))
            .Where(p => p.Value > 0)
            .OrderByDescending(p => p.Value)
            .ToArray();

        var months = new List<InvestmentChartPointDto>();
        for (var offset = 0; offset < 6; offset++)
        {
            var month = sixMonthStart.AddMonths(offset);
            var total = await db.Set<CapitalCall>().AsNoTracking()
                .Where(c => c.Date.Year == month.Year && c.Date.Month == month.Month
                    && (c.Status == CallStatus.Issued || c.Status == CallStatus.Settled))
                .SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0m;
            months.Add(new InvestmentChartPointDto(month.ToString("MMM"), InvestmentMath.Round(total)));
        }

        var recentCalls = await db.Set<CapitalCall>().AsNoTracking()
            .OrderByDescending(c => c.Date)
            .ThenByDescending(c => c.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        var recentDistributions = await db.Set<Distribution>().AsNoTracking()
            .OrderByDescending(d => d.Date)
            .ThenByDescending(d => d.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        return new InvestmentDashboardDto(
            totalCommitted,
            capitalCalled,
            distributionsPaid,
            activeInvestors,
            openInvestments,
            byInvestment,
            months,
            recentCalls.Select(c => new RecentCallDto(
                c.Id,
                c.Number,
                investments.TryGetValue(c.InvestmentId, out var callInvestment) ? callInvestment : "—",
                c.Date,
                c.Amount,
                c.Status.ToString())).ToArray(),
            recentDistributions.Select(d => new RecentDistributionDto(
                d.Id,
                d.Number,
                investments.TryGetValue(d.InvestmentId, out var distributionInvestment)
                    ? distributionInvestment : "—",
                d.Date,
                d.Amount,
                d.Type.ToString(),
                d.Status.ToString())).ToArray());
    }
}
