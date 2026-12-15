using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Budgeting.Domain;
using Rems.Modules.Budgeting.Features.Budgets;
using Rems.Modules.Budgeting.Features.Shared;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Budgeting.Features.Reports;

public sealed record BudgetChartPointDto(string Label, decimal Value);

public sealed record BudgetLineIssueDto(
    Guid BudgetId,
    string BudgetNumber,
    string BudgetName,
    string AccountCode,
    string AccountName,
    string LineType,
    decimal PlannedAmount,
    decimal ActualAmount,
    decimal Variance);

public sealed record BudgetDashboardDto(
    int FiscalYear,
    int TotalBudgets,
    int ActiveBudgets,
    int DraftBudgets,
    decimal PlannedRevenue,
    decimal PlannedExpense,
    decimal PlannedCapital,
    decimal PlannedSurplus,
    decimal ActualRevenue,
    decimal ActualExpense,
    decimal ActualCapital,
    decimal ActualSurplus,
    decimal Variance,
    IReadOnlyList<BudgetChartPointDto> PlannedByType,
    IReadOnlyList<BudgetChartPointDto> ActualSpendByMonth,
    IReadOnlyList<BudgetListItemDto> RecentBudgets,
    IReadOnlyList<BudgetLineIssueDto> Attention);

public sealed record GetBudgetDashboardQuery(int? FiscalYear)
    : IQuery<BudgetDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.dashboard.read";
}

internal sealed class GetBudgetDashboardHandler(
    IApplicationDbContext db,
    BudgetDirectory directory,
    IClock clock)
    : IQueryHandler<GetBudgetDashboardQuery, BudgetDashboardDto>
{
    public async Task<BudgetDashboardDto> Handle(
        GetBudgetDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var fiscalYear = request.FiscalYear ?? clock.UtcNow.Year;

        var budgets = await db.Set<Budget>().AsNoTracking()
            .Where(b => b.FiscalYear == fiscalYear)
            .ToListAsync(cancellationToken);
        var budgetIds = budgets.Select(b => b.Id).ToArray();
        var lines = budgetIds.Length == 0
            ? []
            : await db.Set<BudgetLine>().AsNoTracking()
                .Where(l => budgetIds.Contains(l.BudgetId))
                .ToListAsync(cancellationToken);

        var activeBudgets = budgets.Where(b => b.Status == BudgetStatus.Active).ToArray();
        var activeIds = activeBudgets.Select(b => b.Id).ToHashSet();
        var activeLines = lines.Where(l => activeIds.Contains(l.BudgetId)).ToArray();
        var codes = activeLines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(fiscalYear, codes, cancellationToken);
        var totals = BudgetProjection.Totals(activeLines, actuals);

        var plannedByType = new[]
        {
            new BudgetChartPointDto("Revenue", totals.PlannedRevenue),
            new BudgetChartPointDto("Expense", totals.PlannedExpense),
            new BudgetChartPointDto("Capital", totals.PlannedCapital)
        }.Where(p => p.Value > 0).ToArray();

        var spendCodes = activeLines
            .Where(l => l.LineType != BudgetLineType.Revenue)
            .Select(l => l.AccountCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var monthly = await directory.MonthlyActualsAsync(fiscalYear, spendCodes, cancellationToken);
        var monthlySpend = monthly
            .GroupBy(m => m.Month)
            .ToDictionary(
                g => g.Key,
                g => BudgetMath.Round(g.Sum(m => m.Debit - m.Credit)));

        var months = new List<BudgetChartPointDto>(12);
        for (var month = 1; month <= 12; month++)
        {
            var label = new DateOnly(fiscalYear, month, 1).ToString("MMM");
            months.Add(new BudgetChartPointDto(label,
                monthlySpend.TryGetValue(month, out var value) ? value : 0m));
        }

        var issues = new List<BudgetLineIssueDto>();
        var budgetsById = budgets.ToDictionary(b => b.Id);
        foreach (var line in activeLines)
        {
            actuals.TryGetValue(line.AccountCode, out var balances);
            var actual = BudgetMath.Actual(line.LineType, balances.Debit, balances.Credit);
            var variance = BudgetMath.Round(actual - line.PlannedAmount);
            if (variance == 0 || BudgetMath.IsFavourable(line.LineType, variance)) continue;

            var budget = budgetsById[line.BudgetId];
            issues.Add(new BudgetLineIssueDto(
                budget.Id,
                budget.Number,
                budget.Name,
                line.AccountCode,
                line.AccountName,
                line.LineType.ToString(),
                line.PlannedAmount,
                actual,
                variance));
        }

        var recent = await db.Set<Budget>().AsNoTracking()
            .OrderByDescending(b => b.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);
        var recentIds = recent.Select(b => b.Id).ToArray();
        var recentLines = recentIds.Length == 0
            ? []
            : await db.Set<BudgetLine>().AsNoTracking()
                .Where(l => recentIds.Contains(l.BudgetId))
                .ToListAsync(cancellationToken);

        var recentActuals = new Dictionary<int, IReadOnlyDictionary<string, (decimal Debit, decimal Credit)>>();
        foreach (var group in recentLines.GroupBy(l => recent.First(b => b.Id == l.BudgetId).FiscalYear))
        {
            var groupCodes = group.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            recentActuals[group.Key] = await directory.ActualsByAccountAsync(
                group.Key, groupCodes, cancellationToken);
        }

        var recentList = recent.Select(b =>
        {
            var budgetLines = recentLines.Where(l => l.BudgetId == b.Id).ToArray();
            recentActuals.TryGetValue(b.FiscalYear, out var budgetActuals);
            return BudgetProjection.ListItem(b, budgetLines,
                budgetActuals ?? new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase));
        }).ToArray();

        return new BudgetDashboardDto(
            fiscalYear,
            budgets.Count,
            activeBudgets.Length,
            budgets.Count(b => b.Status == BudgetStatus.Draft),
            totals.PlannedRevenue,
            totals.PlannedExpense,
            totals.PlannedCapital,
            totals.PlannedSurplus,
            totals.ActualRevenue,
            totals.ActualExpense,
            totals.ActualCapital,
            totals.ActualSurplus,
            totals.Variance,
            plannedByType,
            months,
            recentList,
            issues.OrderByDescending(i => Math.Abs(i.Variance)).Take(5).ToArray());
    }
}

public sealed record BudgetAccountOptionDto(string Code, string Name, string Type, bool IsPostable);

public sealed record BudgetAccountOptionsQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<BudgetAccountOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.read";
}

internal sealed class BudgetAccountOptionsHandler(BudgetDirectory directory)
    : IQueryHandler<BudgetAccountOptionsQuery, IReadOnlyList<BudgetAccountOptionDto>>
{
    public async Task<IReadOnlyList<BudgetAccountOptionDto>> Handle(
        BudgetAccountOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var accounts = await directory.ListAccountsAsync(request.Search, request.Limit, cancellationToken);
        return accounts.Select(a => new BudgetAccountOptionDto(a.Code, a.Name, a.Type, a.IsPostable)).ToArray();
    }
}
