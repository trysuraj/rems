using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.Modules.Sales.Features.Shared;
using Rems.Modules.Sales.Features.Targets;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Sales.Features.Dashboard;

public sealed record SalesChartPointDto(string Label, decimal Value);

public sealed record RepPerformanceDto(Guid? RepId, string Name, int Contracts, decimal Value);

public sealed record DevelopmentPerformanceDto(Guid DevelopmentId, string Name, int Contracts, decimal Value);

public sealed record SalesDashboardDto(
    int TotalQuotes,
    int OpenQuotes,
    decimal QuotedValue,
    int TotalContracts,
    int ActiveContracts,
    decimal ContractedValue,
    decimal Collected,
    decimal Outstanding,
    int OverdueInstalments,
    decimal OverdueValue,
    int CancelledContracts,
    decimal AverageContractValue,
    decimal TargetAmount,
    decimal TargetAchieved,
    decimal TargetAttainment,
    IReadOnlyList<SalesChartPointDto> ContractsByStatus,
    IReadOnlyList<SalesChartPointDto> MonthlyBookings,
    IReadOnlyList<RepPerformanceDto> Leaderboard,
    IReadOnlyList<DevelopmentPerformanceDto> TopDevelopments);

public sealed record SalesDashboardQuery : IQuery<SalesDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.dashboard.read";
}

internal sealed class SalesDashboardHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : IQueryHandler<SalesDashboardQuery, SalesDashboardDto>
{
    private static readonly ContractStatus[] BookedStatuses =
    [
        ContractStatus.Active, ContractStatus.Suspended, ContractStatus.Completed
    ];

    public async Task<SalesDashboardDto> Handle(SalesDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var quotes = db.Set<Quote>().AsNoTracking();
        var totalQuotes = await quotes.CountAsync(cancellationToken);
        var openQuotes = await quotes.CountAsync(q =>
            q.Status == QuoteStatus.Draft || q.Status == QuoteStatus.Sent, cancellationToken);
        var quotedValue = await quotes
            .Where(q => q.Status == QuoteStatus.Draft || q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.Accepted)
            .SumAsync(q => (decimal?)q.Total, cancellationToken) ?? 0m;

        var contracts = db.Set<Contract>().AsNoTracking();
        var totalContracts = await contracts.CountAsync(cancellationToken);
        var activeContracts = await contracts.CountAsync(c => c.Status == ContractStatus.Active, cancellationToken);
        var contractedValue = await contracts
            .Where(c => BookedStatuses.Contains(c.Status))
            .SumAsync(c => (decimal?)c.ContractValue, cancellationToken) ?? 0m;
        var cancelledContracts = await contracts.CountAsync(c => c.Status == ContractStatus.Cancelled, cancellationToken);
        var bookedUnits = await contracts.CountAsync(c => BookedStatuses.Contains(c.Status), cancellationToken);

        var depositCollected = await contracts
            .Where(c => c.DepositPaid)
            .SumAsync(c => (decimal?)c.DepositAmount, cancellationToken) ?? 0m;
        var instalmentCollected = await db.Set<InstalmentPayment>().AsNoTracking()
            .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
        var collected = depositCollected + instalmentCollected;

        var unpaidDeposits = await contracts
            .Where(c => !c.DepositPaid && BookedStatuses.Contains(c.Status))
            .SumAsync(c => (decimal?)c.DepositAmount, cancellationToken) ?? 0m;
        var planOutstanding = await db.Set<Instalment>().AsNoTracking()
            .Where(i => i.Status != InstalmentStatus.Cancelled && i.Status != InstalmentStatus.Waived)
            .SumAsync(i => (decimal?)(i.AmountDue - i.AmountPaid), cancellationToken) ?? 0m;
        var outstanding = unpaidDeposits + planOutstanding;

        var overdueQuery = db.Set<Instalment>().AsNoTracking()
            .Where(i => i.DueDate < today
                        && i.AmountDue > i.AmountPaid
                        && i.Status != InstalmentStatus.Cancelled
                        && i.Status != InstalmentStatus.Waived);
        var overdueInstalments = await overdueQuery.CountAsync(cancellationToken);
        var overdueValue = await overdueQuery
            .SumAsync(i => (decimal?)(i.AmountDue - i.AmountPaid), cancellationToken) ?? 0m;

        var contractsByStatus = await contracts
            .GroupBy(c => c.Status)
            .Select(g => new SalesChartPointDto(g.Key.ToString(), g.Count()))
            .ToListAsync(cancellationToken);

        var bookings = await contracts
            .Where(c => BookedStatuses.Contains(c.Status))
            .Select(c => new { c.ContractDate, c.ContractValue })
            .ToListAsync(cancellationToken);

        var monthlyBookings = new List<SalesChartPointDto>();
        for (var offset = 5; offset >= 0; offset--)
        {
            var month = new DateOnly(today.Year, today.Month, 1).AddMonths(-offset);
            var next = month.AddMonths(1);
            var value = bookings
                .Where(b => b.ContractDate >= month && b.ContractDate < next)
                .Sum(b => b.ContractValue);
            monthlyBookings.Add(new SalesChartPointDto(month.ToString("MMM yyyy"), value));
        }

        var repGroups = await contracts
            .Where(c => BookedStatuses.Contains(c.Status) && c.SalesRepId != null)
            .GroupBy(c => c.SalesRepId!.Value)
            .Select(g => new { RepId = g.Key, Value = g.Sum(c => c.ContractValue), Count = g.Count() })
            .OrderByDescending(x => x.Value)
            .Take(5)
            .ToListAsync(cancellationToken);

        var developmentGroups = await contracts
            .Where(c => BookedStatuses.Contains(c.Status))
            .GroupBy(c => c.DevelopmentId)
            .Select(g => new { DevelopmentId = g.Key, Value = g.Sum(c => c.ContractValue), Count = g.Count() })
            .OrderByDescending(x => x.Value)
            .Take(5)
            .ToListAsync(cancellationToken);

        var lookup = await directory.ResolveAsync(
            [],
            developmentGroups.Select(x => x.DevelopmentId),
            [],
            repGroups.Select(x => x.RepId),
            cancellationToken);

        var leaderboard = repGroups
            .Select(x => new RepPerformanceDto(x.RepId, lookup.UserName(x.RepId) ?? "Unassigned", x.Count, x.Value))
            .ToArray();

        var topDevelopments = developmentGroups
            .Select(x => new DevelopmentPerformanceDto(x.DevelopmentId, lookup.DevelopmentName(x.DevelopmentId), x.Count, x.Value))
            .ToArray();

        var targets = await db.Set<SalesTarget>().AsNoTracking()
            .Where(t => t.PeriodStart <= today && t.PeriodEnd >= today)
            .ToListAsync(cancellationToken);

        var target = targets
            .OrderBy(t => t.Scope == SalesTargetScope.Team ? 0 : 1)
            .ThenByDescending(t => t.PeriodStart)
            .FirstOrDefault();

        var targetAmount = target?.TargetAmount ?? 0m;
        var targetAchieved = target is null
            ? 0m
            : (await TargetAchievement.CalculateAsync(db, target, cancellationToken)).Amount;
        var targetAttainment = targetAmount <= 0
            ? 0m
            : decimal.Round(targetAchieved / targetAmount * 100m, 1, MidpointRounding.AwayFromZero);

        return new SalesDashboardDto(
            totalQuotes,
            openQuotes,
            quotedValue,
            totalContracts,
            activeContracts,
            contractedValue,
            collected,
            outstanding,
            overdueInstalments,
            overdueValue,
            cancelledContracts,
            bookedUnits == 0 ? 0m : decimal.Round(contractedValue / bookedUnits, 2, MidpointRounding.AwayFromZero),
            targetAmount,
            targetAchieved,
            targetAttainment,
            contractsByStatus,
            monthlyBookings,
            leaderboard,
            topDevelopments);
    }
}
