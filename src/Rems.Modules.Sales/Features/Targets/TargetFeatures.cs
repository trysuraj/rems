using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales.Features.Targets;

public sealed record SalesTargetDto(
    Guid Id,
    string Period,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Scope,
    string ScopeName,
    Guid? ScopeReferenceId,
    decimal TargetAmount,
    int TargetUnits,
    string Currency,
    string? Notes,
    decimal AchievedAmount,
    int AchievedUnits,
    decimal AttainmentPercent);

public sealed record ListSalesTargetsQuery(PageRequest Page)
    : IQuery<PagedResult<SalesTargetDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.targets.read";
}

internal sealed class ListSalesTargetsHandler(IApplicationDbContext db)
    : IQueryHandler<ListSalesTargetsQuery, PagedResult<SalesTargetDto>>
{
    public async Task<PagedResult<SalesTargetDto>> Handle(ListSalesTargetsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<SalesTarget>().AsNoTracking();

        var total = await query.CountAsync(cancellationToken);
        var targets = await query
            .OrderByDescending(t => t.PeriodStart)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var items = new List<SalesTargetDto>(targets.Count);
        foreach (var target in targets)
        {
            var (amount, units) = await TargetAchievement.CalculateAsync(db, target, cancellationToken);
            items.Add(ToDto(target, amount, units));
        }

        return new PagedResult<SalesTargetDto>(items, page.SafePage, page.SafePageSize, total);
    }

    internal static SalesTargetDto ToDto(SalesTarget target, decimal achievedAmount, int achievedUnits) => new(
        target.Id,
        target.Period,
        target.PeriodStart,
        target.PeriodEnd,
        target.Scope.ToString(),
        target.ScopeName,
        target.ScopeReferenceId,
        target.TargetAmount,
        target.TargetUnits,
        target.Currency,
        target.Notes,
        achievedAmount,
        achievedUnits,
        target.TargetAmount <= 0
            ? 0m
            : decimal.Round(achievedAmount / target.TargetAmount * 100m, 1, MidpointRounding.AwayFromZero));
}

internal static class TargetAchievement
{
    public static async Task<(decimal Amount, int Units)> CalculateAsync(
        IApplicationDbContext db,
        SalesTarget target,
        CancellationToken cancellationToken)
    {
        var query = db.Set<Contract>().AsNoTracking()
            .Where(c => c.ContractDate >= target.PeriodStart
                        && c.ContractDate <= target.PeriodEnd
                        && (c.Status == ContractStatus.Active
                            || c.Status == ContractStatus.Suspended
                            || c.Status == ContractStatus.Completed));

        if (target.Scope == SalesTargetScope.Rep && target.ScopeReferenceId is { } rep)
            query = query.Where(c => c.SalesRepId == rep);
        if (target.Scope == SalesTargetScope.Development && target.ScopeReferenceId is { } development)
            query = query.Where(c => c.DevelopmentId == development);

        var amount = await query.SumAsync(c => (decimal?)c.ContractValue, cancellationToken) ?? 0m;
        var units = await query.CountAsync(cancellationToken);
        return (amount, units);
    }
}

public sealed record CreateSalesTargetCommand(
    string Period,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    SalesTargetScope Scope,
    string ScopeName,
    Guid? ScopeReferenceId,
    decimal TargetAmount,
    int TargetUnits,
    string Currency,
    string? Notes) : ICommand<SalesTargetDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.targets.create";
}

internal sealed class CreateSalesTargetValidator : AbstractValidator<CreateSalesTargetCommand>
{
    public CreateSalesTargetValidator()
    {
        RuleFor(x => x.Period).NotEmpty().MaximumLength(40);
        RuleFor(x => x.ScopeName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TargetAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TargetUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

internal sealed class CreateSalesTargetHandler(IApplicationDbContext db)
    : ICommandHandler<CreateSalesTargetCommand, SalesTargetDto>
{
    public async Task<SalesTargetDto> Handle(CreateSalesTargetCommand request, CancellationToken cancellationToken)
    {
        var target = SalesTarget.Create(
            request.Period,
            request.PeriodStart,
            request.PeriodEnd,
            request.Scope,
            request.ScopeName,
            request.ScopeReferenceId,
            request.TargetAmount,
            request.TargetUnits,
            request.Currency,
            request.Notes);

        db.Set<SalesTarget>().Add(target);
        await db.SaveChangesAsync(cancellationToken);

        var (amount, units) = await TargetAchievement.CalculateAsync(db, target, cancellationToken);
        return ListSalesTargetsHandler.ToDto(target, amount, units);
    }
}

public sealed record UpdateSalesTargetCommand(
    Guid Id,
    string Period,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    SalesTargetScope Scope,
    string ScopeName,
    Guid? ScopeReferenceId,
    decimal TargetAmount,
    int TargetUnits,
    string Currency,
    string? Notes) : ICommand<SalesTargetDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.targets.update";
}

internal sealed class UpdateSalesTargetValidator : AbstractValidator<UpdateSalesTargetCommand>
{
    public UpdateSalesTargetValidator()
    {
        RuleFor(x => x.Period).NotEmpty().MaximumLength(40);
        RuleFor(x => x.ScopeName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TargetAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TargetUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

internal sealed class UpdateSalesTargetHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateSalesTargetCommand, SalesTargetDto>
{
    public async Task<SalesTargetDto> Handle(UpdateSalesTargetCommand request, CancellationToken cancellationToken)
    {
        var target = await db.Set<SalesTarget>()
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Sales target", request.Id);

        var updated = SalesTarget.Create(
            request.Period,
            request.PeriodStart,
            request.PeriodEnd,
            request.Scope,
            request.ScopeName,
            request.ScopeReferenceId,
            request.TargetAmount,
            request.TargetUnits,
            request.Currency,
            request.Notes);

        target.Period = updated.Period;
        target.PeriodStart = updated.PeriodStart;
        target.PeriodEnd = updated.PeriodEnd;
        target.Scope = updated.Scope;
        target.ScopeName = updated.ScopeName;
        target.ScopeReferenceId = updated.ScopeReferenceId;
        target.TargetAmount = updated.TargetAmount;
        target.TargetUnits = updated.TargetUnits;
        target.Currency = updated.Currency;
        target.Notes = updated.Notes;

        await db.SaveChangesAsync(cancellationToken);

        var (amount, units) = await TargetAchievement.CalculateAsync(db, target, cancellationToken);
        return ListSalesTargetsHandler.ToDto(target, amount, units);
    }
}

public sealed record DeleteSalesTargetCommand(Guid Id) : ICommand<bool>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.targets.delete";
}

internal sealed class DeleteSalesTargetHandler(IApplicationDbContext db)
    : ICommandHandler<DeleteSalesTargetCommand, bool>
{
    public async Task<bool> Handle(DeleteSalesTargetCommand request, CancellationToken cancellationToken)
    {
        var target = await db.Set<SalesTarget>()
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Sales target", request.Id);

        db.Set<SalesTarget>().Remove(target);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
