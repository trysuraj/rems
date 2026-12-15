namespace Rems.Web.Models;

public sealed record BudgetAccountOptionDto(string Code, string Name, string Type, bool IsPostable);

public sealed record BudgetChartPointDto(string Label, decimal Value);

public sealed record BudgetLineDto(
    Guid Id,
    string AccountCode,
    string AccountName,
    string LineType,
    string? Description,
    decimal PlannedAmount,
    decimal ActualAmount,
    decimal Variance,
    bool Favourable,
    string? Notes);

public sealed record BudgetDto(
    Guid Id,
    string Number,
    string Name,
    int FiscalYear,
    string Scope,
    string? ScopeName,
    string Currency,
    string Status,
    string? Notes,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? CreatedAt,
    int LineCount,
    decimal PlannedRevenue,
    decimal PlannedExpense,
    decimal PlannedCapital,
    decimal PlannedSurplus,
    decimal ActualRevenue,
    decimal ActualExpense,
    decimal ActualCapital,
    decimal ActualSurplus,
    decimal Variance,
    IReadOnlyList<BudgetLineDto> Lines);

public sealed record BudgetListItemDto(
    Guid Id,
    string Number,
    string Name,
    int FiscalYear,
    string Scope,
    string? ScopeName,
    string Currency,
    string Status,
    int LineCount,
    decimal PlannedRevenue,
    decimal PlannedExpense,
    decimal PlannedCapital,
    decimal PlannedSurplus,
    decimal ActualRevenue,
    decimal ActualExpense,
    decimal ActualCapital,
    decimal ActualSurplus,
    decimal Variance);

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
