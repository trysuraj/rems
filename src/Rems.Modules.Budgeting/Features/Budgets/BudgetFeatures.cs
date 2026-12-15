using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Budgeting.Domain;
using Rems.Modules.Budgeting.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Budgeting.Features.Budgets;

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

internal sealed record BudgetAmounts(
    decimal PlannedRevenue,
    decimal PlannedExpense,
    decimal PlannedCapital,
    decimal PlannedSurplus,
    decimal ActualRevenue,
    decimal ActualExpense,
    decimal ActualCapital,
    decimal ActualSurplus,
    decimal Variance);

internal static class BudgetProjection
{
    public static BudgetAmounts Totals(
        IReadOnlyCollection<BudgetLine> lines,
        IReadOnlyDictionary<string, (decimal Debit, decimal Credit)> actuals)
    {
        var plannedRevenue = 0m;
        var plannedExpense = 0m;
        var plannedCapital = 0m;
        var actualRevenue = 0m;
        var actualExpense = 0m;
        var actualCapital = 0m;

        foreach (var line in lines)
        {
            actuals.TryGetValue(line.AccountCode, out var balances);
            var actual = BudgetMath.Actual(line.LineType, balances.Debit, balances.Credit);

            switch (line.LineType)
            {
                case BudgetLineType.Revenue:
                    plannedRevenue += line.PlannedAmount;
                    actualRevenue += actual;
                    break;
                case BudgetLineType.Capital:
                    plannedCapital += line.PlannedAmount;
                    actualCapital += actual;
                    break;
                default:
                    plannedExpense += line.PlannedAmount;
                    actualExpense += actual;
                    break;
            }
        }

        var plannedSurplus = BudgetMath.Round(plannedRevenue - plannedExpense);
        var actualSurplus = BudgetMath.Round(actualRevenue - actualExpense);

        return new BudgetAmounts(
            BudgetMath.Round(plannedRevenue),
            BudgetMath.Round(plannedExpense),
            BudgetMath.Round(plannedCapital),
            plannedSurplus,
            BudgetMath.Round(actualRevenue),
            BudgetMath.Round(actualExpense),
            BudgetMath.Round(actualCapital),
            actualSurplus,
            BudgetMath.Round(actualSurplus - plannedSurplus));
    }

    public static BudgetLineDto Line(
        BudgetLine line,
        IReadOnlyDictionary<string, (decimal Debit, decimal Credit)> actuals)
    {
        actuals.TryGetValue(line.AccountCode, out var balances);
        var actual = BudgetMath.Actual(line.LineType, balances.Debit, balances.Credit);
        var variance = BudgetMath.Round(actual - line.PlannedAmount);
        return new BudgetLineDto(
            line.Id,
            line.AccountCode,
            line.AccountName,
            line.LineType.ToString(),
            line.Description,
            line.PlannedAmount,
            actual,
            variance,
            BudgetMath.IsFavourable(line.LineType, variance),
            line.Notes);
    }

    public static BudgetDto Detail(
        Budget budget,
        IReadOnlyDictionary<string, (decimal Debit, decimal Credit)> actuals)
    {
        var lines = budget.Lines.OrderBy(l => l.AccountCode).ToArray();
        var totals = Totals(lines, actuals);
        return new BudgetDto(
            budget.Id,
            budget.Number,
            budget.Name,
            budget.FiscalYear,
            budget.Scope.ToString(),
            budget.ScopeName,
            budget.Currency,
            budget.Status.ToString(),
            budget.Notes,
            budget.ApprovedAt,
            budget.ActivatedAt,
            budget.ClosedAt,
            budget.CreatedAt,
            lines.Length,
            totals.PlannedRevenue,
            totals.PlannedExpense,
            totals.PlannedCapital,
            totals.PlannedSurplus,
            totals.ActualRevenue,
            totals.ActualExpense,
            totals.ActualCapital,
            totals.ActualSurplus,
            totals.Variance,
            lines.Select(l => Line(l, actuals)).ToArray());
    }

    public static BudgetListItemDto ListItem(
        Budget budget,
        IReadOnlyCollection<BudgetLine> lines,
        IReadOnlyDictionary<string, (decimal Debit, decimal Credit)> actuals)
    {
        var totals = Totals(lines, actuals);
        return new BudgetListItemDto(
            budget.Id,
            budget.Number,
            budget.Name,
            budget.FiscalYear,
            budget.Scope.ToString(),
            budget.ScopeName,
            budget.Currency,
            budget.Status.ToString(),
            lines.Count,
            totals.PlannedRevenue,
            totals.PlannedExpense,
            totals.PlannedCapital,
            totals.PlannedSurplus,
            totals.ActualRevenue,
            totals.ActualExpense,
            totals.ActualCapital,
            totals.ActualSurplus,
            totals.Variance);
    }

    public static async Task<(Budget Budget, IReadOnlyDictionary<string, (decimal Debit, decimal Credit)> Actuals)>
        LoadDetailAsync(IApplicationDbContext db, BudgetDirectory directory, Guid budgetId, CancellationToken ct)
    {
        var budget = await db.Set<Budget>()
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == budgetId, ct)
            ?? throw new NotFoundException("Budget", budgetId);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, ct);
        return (budget, actuals);
    }
}

public sealed record ListBudgetsQuery(
    string? Search,
    int? FiscalYear,
    BudgetStatus? Status,
    BudgetScope? Scope,
    PageRequest Page) : IQuery<PagedResult<BudgetListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.read";
}

internal sealed class ListBudgetsHandler(IApplicationDbContext db, BudgetDirectory directory)
    : IQueryHandler<ListBudgetsQuery, PagedResult<BudgetListItemDto>>
{
    public async Task<PagedResult<BudgetListItemDto>> Handle(
        ListBudgetsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Budget>().AsNoTracking();

        if (request.FiscalYear.HasValue) query = query.Where(b => b.FiscalYear == request.FiscalYear.Value);
        if (request.Status.HasValue) query = query.Where(b => b.Status == request.Status.Value);
        if (request.Scope.HasValue) query = query.Where(b => b.Scope == request.Scope.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(b => b.Number.Contains(term) || b.Name.Contains(term)
                || (b.ScopeName != null && b.ScopeName.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var budgets = await query
            .OrderByDescending(b => b.FiscalYear)
            .ThenBy(b => b.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var ids = budgets.Select(b => b.Id).ToArray();
        var lines = await db.Set<BudgetLine>().AsNoTracking()
            .Where(l => ids.Contains(l.BudgetId))
            .ToListAsync(cancellationToken);

        var byBudget = lines.GroupBy(l => l.BudgetId).ToDictionary(g => g.Key, g => g.ToArray());

        var actualsByYear = new Dictionary<int, IReadOnlyDictionary<string, (decimal Debit, decimal Credit)>>();
        foreach (var yearGroup in lines.GroupBy(l => budgets.First(b => b.Id == l.BudgetId).FiscalYear))
        {
            var codes = yearGroup.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            actualsByYear[yearGroup.Key] = await directory.ActualsByAccountAsync(
                yearGroup.Key, codes, cancellationToken);
        }

        return new PagedResult<BudgetListItemDto>(
            budgets.Select(b =>
            {
                byBudget.TryGetValue(b.Id, out var budgetLines);
                actualsByYear.TryGetValue(b.FiscalYear, out var actuals);
                return BudgetProjection.ListItem(b, budgetLines ?? [],
                    actuals ?? new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase));
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetBudgetQuery(Guid Id) : IQuery<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.read";
}

internal sealed class GetBudgetHandler(IApplicationDbContext db, BudgetDirectory directory)
    : IQueryHandler<GetBudgetQuery, BudgetDto>
{
    public async Task<BudgetDto> Handle(GetBudgetQuery request, CancellationToken cancellationToken)
    {
        var (budget, actuals) = await BudgetProjection.LoadDetailAsync(
            db, directory, request.Id, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record CreateBudgetCommand(
    string Name,
    int FiscalYear,
    BudgetScope Scope,
    string? ScopeName,
    string Currency,
    string? Notes) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.create";
}

internal sealed class CreateBudgetValidator : AbstractValidator<CreateBudgetCommand>
{
    public CreateBudgetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.FiscalYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.ScopeName).MaximumLength(160);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateBudgetHandler(IApplicationDbContext db)
    : ICommandHandler<CreateBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(CreateBudgetCommand request, CancellationToken cancellationToken)
    {
        var number = await BudgetNumbers.NextBudgetAsync(db, request.FiscalYear, cancellationToken);
        var budget = Budget.Create(number, request.Name, request.FiscalYear, request.Scope,
            request.ScopeName, request.Currency, request.Notes);

        db.Set<Budget>().Add(budget);
        await db.SaveChangesAsync(cancellationToken);

        return BudgetProjection.Detail(budget, new Dictionary<string, (decimal, decimal)>());
    }
}

public sealed record UpdateBudgetCommand(
    Guid Id,
    string Name,
    int FiscalYear,
    BudgetScope Scope,
    string? ScopeName,
    string Currency,
    string? Notes) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.update";
}

internal sealed class UpdateBudgetValidator : AbstractValidator<UpdateBudgetCommand>
{
    public UpdateBudgetValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.FiscalYear).InclusiveBetween(2000, 2100);
        RuleFor(x => x.ScopeName).MaximumLength(160);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateBudgetHandler(IApplicationDbContext db, BudgetDirectory directory)
    : ICommandHandler<UpdateBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(UpdateBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>()
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Budget", request.Id);

        budget.Update(request.Name, request.FiscalYear, request.Scope, request.ScopeName,
            request.Currency, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record AddBudgetLineCommand(
    Guid BudgetId,
    string AccountCode,
    string AccountName,
    BudgetLineType LineType,
    string? Description,
    decimal PlannedAmount,
    string? Notes) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.update";
}

internal sealed class AddBudgetLineValidator : AbstractValidator<AddBudgetLineCommand>
{
    public AddBudgetLineValidator()
    {
        RuleFor(x => x.AccountCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.AccountName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(300);
        RuleFor(x => x.PlannedAmount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class AddBudgetLineHandler(IApplicationDbContext db, BudgetDirectory directory)
    : ICommandHandler<AddBudgetLineCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(AddBudgetLineCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>()
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new NotFoundException("Budget", request.BudgetId);

        var line = BudgetLine.Create(request.AccountCode, request.AccountName, request.LineType,
            request.Description, request.PlannedAmount, request.Notes);
        budget.AddLine(line);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record UpdateBudgetLineCommand(
    Guid BudgetId,
    Guid LineId,
    string AccountCode,
    string AccountName,
    BudgetLineType LineType,
    string? Description,
    decimal PlannedAmount,
    string? Notes) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.update";
}

internal sealed class UpdateBudgetLineValidator : AbstractValidator<UpdateBudgetLineCommand>
{
    public UpdateBudgetLineValidator()
    {
        RuleFor(x => x.AccountCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.AccountName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(300);
        RuleFor(x => x.PlannedAmount).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateBudgetLineHandler(IApplicationDbContext db, BudgetDirectory directory)
    : ICommandHandler<UpdateBudgetLineCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(UpdateBudgetLineCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>()
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new NotFoundException("Budget", request.BudgetId);

        if (budget.Status != BudgetStatus.Draft)
            throw new DomainException("budget.locked", "Only a draft budget can change lines.");

        var line = budget.Lines.FirstOrDefault(l => l.Id == request.LineId)
            ?? throw new NotFoundException("Budget line", request.LineId);

        var duplicate = budget.Lines.Any(l => l.Id != line.Id
            && string.Equals(l.AccountCode, request.AccountCode, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
            throw new DomainException("budget.line.account.duplicate",
                "This account already has a line on the budget.");

        line.Update(request.AccountCode, request.AccountName, request.LineType,
            request.Description, request.PlannedAmount, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record RemoveBudgetLineCommand(Guid BudgetId, Guid LineId)
    : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.update";
}

internal sealed class RemoveBudgetLineHandler(IApplicationDbContext db, BudgetDirectory directory)
    : ICommandHandler<RemoveBudgetLineCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(RemoveBudgetLineCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>()
            .Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new NotFoundException("Budget", request.BudgetId);

        budget.RemoveLine(request.LineId);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record ApproveBudgetCommand(Guid Id) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.approve";
}

internal sealed class ApproveBudgetHandler(IApplicationDbContext db, IClock clock, BudgetDirectory directory)
    : ICommandHandler<ApproveBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(ApproveBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>().Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Budget", request.Id);

        budget.Approve(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record ActivateBudgetCommand(Guid Id) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.activate";
}

internal sealed class ActivateBudgetHandler(IApplicationDbContext db, IClock clock, BudgetDirectory directory)
    : ICommandHandler<ActivateBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(ActivateBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>().Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Budget", request.Id);

        budget.Activate(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record CloseBudgetCommand(Guid Id) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.close";
}

internal sealed class CloseBudgetHandler(IApplicationDbContext db, IClock clock, BudgetDirectory directory)
    : ICommandHandler<CloseBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(CloseBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>().Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Budget", request.Id);

        budget.Close(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}

public sealed record CancelBudgetCommand(Guid Id) : ICommand<BudgetDto>, ISecuredRequest
{
    public string? RequiredModule => "budgeting";
    public string? RequiredPermission => "budgeting.budgets.cancel";
}

internal sealed class CancelBudgetHandler(IApplicationDbContext db, BudgetDirectory directory)
    : ICommandHandler<CancelBudgetCommand, BudgetDto>
{
    public async Task<BudgetDto> Handle(CancelBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Set<Budget>().Include(b => b.Lines)
            .FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Budget", request.Id);

        budget.Cancel();
        await db.SaveChangesAsync(cancellationToken);

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var actuals = await directory.ActualsByAccountAsync(budget.FiscalYear, codes, cancellationToken);
        return BudgetProjection.Detail(budget, actuals);
    }
}
