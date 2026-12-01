using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.Modules.Sales.Features.PaymentPlans;
using Rems.Modules.Sales.Features.Shared;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales.Features.Contracts;

public sealed record ContractLineDto(
    Guid Id,
    string Description,
    string ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal Discount,
    decimal TaxAmount,
    decimal LineTotal,
    int SortOrder);

public sealed record ContractListItemDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    string Type,
    string Status,
    DateOnly ContractDate,
    DateOnly? EffectiveDate,
    string Currency,
    decimal ContractValue,
    decimal DepositAmount,
    bool DepositPaid,
    decimal AmountPaid,
    decimal Balance,
    bool HasPaymentPlan,
    string? SalesRep,
    DateTimeOffset CreatedAt);

public sealed record ContractDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    Guid? QuoteId,
    Guid? ReservationId,
    string Type,
    string Status,
    DateOnly ContractDate,
    DateOnly? EffectiveDate,
    DateOnly? CompletionDate,
    string Currency,
    decimal ContractValue,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal DepositAmount,
    bool DepositPaid,
    decimal AmountPaid,
    decimal Balance,
    Guid? SalesRepId,
    string? SalesRep,
    string? Terms,
    string? SpecialConditions,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? SuspendedAt,
    string? SuspensionReason,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<ContractLineDto> Lines,
    PaymentPlanDto? PaymentPlan,
    DateTimeOffset CreatedAt);

internal static class ContractMappings
{
    public static ContractLineDto ToDto(ContractLine line) => new(
        line.Id,
        line.Description,
        line.ItemType.ToString(),
        line.ReferenceId,
        line.Quantity,
        line.UnitPrice,
        line.Discount,
        line.TaxAmount,
        line.LineTotal,
        line.SortOrder);

    public static ContractListItemDto ToListItem(Contract contract, SalesLookup lookup, decimal instalmentPaid) => new(
        contract.Id,
        contract.Number,
        contract.CustomerId,
        lookup.CustomerName(contract.CustomerId),
        contract.DevelopmentId,
        lookup.DevelopmentName(contract.DevelopmentId),
        contract.PlotId,
        lookup.PlotNumber(contract.PlotId),
        contract.Type.ToString(),
        contract.Status.ToString(),
        contract.ContractDate,
        contract.EffectiveDate,
        contract.Currency,
        contract.ContractValue,
        contract.DepositAmount,
        contract.DepositPaid,
        AmountPaid(contract, instalmentPaid),
        Balance(contract, instalmentPaid),
        contract.CurrentPaymentPlan is not null,
        lookup.UserName(contract.SalesRepId),
        contract.CreatedAt);

    public static ContractDto ToDto(Contract contract, SalesLookup lookup)
    {
        var plan = contract.CurrentPaymentPlan;
        var instalmentPaid = plan?.Instalments.Sum(i => i.AmountPaid) ?? 0m;

        return new ContractDto(
            contract.Id,
            contract.Number,
            contract.CustomerId,
            lookup.CustomerName(contract.CustomerId),
            contract.DevelopmentId,
            lookup.DevelopmentName(contract.DevelopmentId),
            contract.PlotId,
            lookup.PlotNumber(contract.PlotId),
            contract.QuoteId,
            contract.ReservationId,
            contract.Type.ToString(),
            contract.Status.ToString(),
            contract.ContractDate,
            contract.EffectiveDate,
            contract.CompletionDate,
            contract.Currency,
            contract.ContractValue,
            contract.DiscountTotal,
            contract.TaxTotal,
            contract.DepositAmount,
            contract.DepositPaid,
            AmountPaid(contract, instalmentPaid),
            Balance(contract, instalmentPaid),
            contract.SalesRepId,
            lookup.UserName(contract.SalesRepId),
            contract.Terms,
            contract.SpecialConditions,
            contract.SubmittedAt,
            contract.ActivatedAt,
            contract.SuspendedAt,
            contract.SuspensionReason,
            contract.CancelledAt,
            contract.CancellationReason,
            contract.CompletedAt,
            contract.Lines.OrderBy(l => l.SortOrder).Select(ToDto).ToArray(),
            plan is null ? null : PaymentPlanMappings.ToDto(plan),
            contract.CreatedAt);
    }

    private static decimal AmountPaid(Contract contract, decimal instalmentPaid) =>
        (contract.DepositPaid ? contract.DepositAmount : 0m) + instalmentPaid;

    private static decimal Balance(Contract contract, decimal instalmentPaid) =>
        decimal.Round(contract.ContractValue - AmountPaid(contract, instalmentPaid), 2, MidpointRounding.AwayFromZero);
}

public sealed record ContractLineInput(
    string Description,
    QuoteLineType ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal Discount,
    decimal TaxAmount);

public sealed record CreateContractCommand(
    Guid CustomerId,
    Guid DevelopmentId,
    Guid? PlotId,
    Guid? QuoteId,
    ContractType Type,
    string Currency,
    decimal ContractValue,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal DepositAmount,
    Guid? SalesRepId,
    string? Terms,
    string? SpecialConditions,
    IReadOnlyList<ContractLineInput> Lines) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.create";
}

internal sealed class CreateContractValidator : AbstractValidator<CreateContractCommand>
{
    public CreateContractValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DevelopmentId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ContractValue).GreaterThan(0);
        RuleFor(x => x.DiscountTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DepositAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Terms).MaximumLength(2000);
        RuleFor(x => x.SpecialConditions).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreateContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<CreateContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(CreateContractCommand request, CancellationToken cancellationToken)
    {
        var lookup = await directory.ResolveAsync(
            [request.CustomerId],
            [request.DevelopmentId],
            request.PlotId is { } plotId ? [plotId] : [],
            [],
            cancellationToken);

        if (lookup.Customer(request.CustomerId) is null)
            throw new NotFoundException("Customer", request.CustomerId);
        if (lookup.Development(request.DevelopmentId) is null)
            throw new NotFoundException("Development", request.DevelopmentId);

        var plot = lookup.Plot(request.PlotId);
        if (request.PlotId is not null && plot is null)
            throw new NotFoundException("Plot", request.PlotId);
        if (plot is not null && plot.DevelopmentId != request.DevelopmentId)
            throw new ConflictException("The selected plot belongs to a different development.");

        if (request.PlotId is not null)
        {
            var live = new[]
            {
                ContractStatus.Draft, ContractStatus.PendingApproval,
                ContractStatus.Active, ContractStatus.Suspended
            };

            var alreadyContracted = await db.Set<Contract>()
                .AnyAsync(c => c.PlotId == request.PlotId && live.Contains(c.Status), cancellationToken);
            if (alreadyContracted)
                throw new ConflictException("This plot already has a live contract.");
        }

        var now = clock.UtcNow;
        var number = await SalesNumbers.NextContractAsync(db, DateOnly.FromDateTime(now.UtcDateTime), cancellationToken);
        var contract = Contract.Create(
            number,
            request.CustomerId,
            request.DevelopmentId,
            request.PlotId,
            request.QuoteId,
            null,
            request.Type,
            request.Currency,
            request.ContractValue,
            request.DiscountTotal,
            request.TaxTotal,
            request.DepositAmount,
            request.SalesRepId ?? currentUser.UserId,
            request.Terms,
            request.SpecialConditions,
            now);

        contract.ReplaceLines(BuildLines(request, plot));
        db.Set<Contract>().Add(contract);
        await db.SaveChangesAsync(cancellationToken);

        return await GetContractHandler.LoadDtoAsync(db, directory, contract.Id, cancellationToken);
    }

    internal static List<ContractLine> BuildLines(CreateContractCommand request, PlotRef? plot)
    {
        if (request.Lines.Count > 0)
        {
            return request.Lines.Select(line => ContractLine.Create(
                    line.Description,
                    line.ItemType,
                    line.ReferenceId,
                    line.Quantity,
                    line.UnitPrice,
                    line.Discount,
                    line.TaxAmount))
                .ToList();
        }

        var unitPrice = request.ContractValue + request.DiscountTotal - request.TaxTotal;
        if (unitPrice < 0) unitPrice = request.ContractValue;

        return
        [
            ContractLine.Create(
                plot is null ? "Contract value" : $"Plot {plot.PlotNumber} — {plot.DevelopmentName}",
                plot is null ? QuoteLineType.Service : QuoteLineType.Plot,
                plot?.Id,
                1,
                unitPrice,
                request.DiscountTotal,
                request.TaxTotal)
        ];
    }
}

public sealed record UpdateContractCommand(
    Guid Id,
    Guid CustomerId,
    Guid DevelopmentId,
    Guid? PlotId,
    ContractType Type,
    string Currency,
    decimal ContractValue,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal DepositAmount,
    Guid? SalesRepId,
    string? Terms,
    string? SpecialConditions,
    IReadOnlyList<ContractLineInput> Lines) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.update";
}

internal sealed class UpdateContractValidator : AbstractValidator<UpdateContractCommand>
{
    public UpdateContractValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DevelopmentId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ContractValue).GreaterThan(0);
        RuleFor(x => x.DiscountTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DepositAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Terms).MaximumLength(2000);
        RuleFor(x => x.SpecialConditions).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.Discount).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class UpdateContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory) : ICommandHandler<UpdateContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(UpdateContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>()
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Contract", request.Id);

        if (contract.Status != ContractStatus.Draft)
            throw new ConflictException("Only a draft contract can be edited; raise an amendment after activation.");

        var lookup = await directory.ResolveAsync(
            [request.CustomerId],
            [request.DevelopmentId],
            request.PlotId is { } plotId ? [plotId] : [],
            [],
            cancellationToken);

        if (lookup.Customer(request.CustomerId) is null)
            throw new NotFoundException("Customer", request.CustomerId);
        if (lookup.Development(request.DevelopmentId) is null)
            throw new NotFoundException("Development", request.DevelopmentId);

        var plot = lookup.Plot(request.PlotId);
        if (request.PlotId is not null && plot is null)
            throw new NotFoundException("Plot", request.PlotId);
        if (plot is not null && plot.DevelopmentId != request.DevelopmentId)
            throw new ConflictException("The selected plot belongs to a different development.");

        if (request.PlotId is not null && request.PlotId != contract.PlotId)
        {
            var live = new[]
            {
                ContractStatus.Draft, ContractStatus.PendingApproval,
                ContractStatus.Active, ContractStatus.Suspended
            };

            var alreadyContracted = await db.Set<Contract>()
                .AnyAsync(c => c.PlotId == request.PlotId && c.Id != contract.Id && live.Contains(c.Status), cancellationToken);
            if (alreadyContracted)
                throw new ConflictException("This plot already has a live contract.");
        }

        contract.CustomerId = request.CustomerId;
        contract.DevelopmentId = request.DevelopmentId;
        contract.PlotId = request.PlotId;
        contract.Type = request.Type;
        contract.Currency = Quote.NormaliseCurrency(request.Currency);
        contract.ContractValue = request.ContractValue;
        contract.DiscountTotal = request.DiscountTotal;
        contract.TaxTotal = request.TaxTotal;
        contract.DepositAmount = request.DepositAmount;
        contract.SalesRepId = request.SalesRepId;
        contract.Terms = Quote.Clean(request.Terms);
        contract.SpecialConditions = Quote.Clean(request.SpecialConditions);

        var lines = request.Lines.Count > 0
            ? request.Lines.Select(line => ContractLine.Create(
                    line.Description, line.ItemType, line.ReferenceId,
                    line.Quantity, line.UnitPrice, line.Discount, line.TaxAmount))
                .ToList()
            : CreateContractHandler.BuildLines(
                new CreateContractCommand(
                    request.CustomerId, request.DevelopmentId, request.PlotId, null, request.Type,
                    request.Currency, request.ContractValue, request.DiscountTotal, request.TaxTotal,
                    request.DepositAmount, request.SalesRepId, request.Terms, request.SpecialConditions, []),
                plot);

        contract.ReplaceLines(lines);
        await db.SaveChangesAsync(cancellationToken);

        return await GetContractHandler.LoadDtoAsync(db, directory, contract.Id, cancellationToken);
    }
}

public sealed record ListContractsQuery(
    ContractStatus? Status,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<ContractListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.read";
}

internal sealed class ListContractsHandler(IApplicationDbContext db, SalesDirectory directory)
    : IQueryHandler<ListContractsQuery, PagedResult<ContractListItemDto>>
{
    public async Task<PagedResult<ContractListItemDto>> Handle(ListContractsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Contract>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(term) || (c.Terms != null && c.Terms.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var contracts = await query
            .OrderByDescending(c => c.ContractDate)
            .ThenByDescending(c => c.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var contractIds = contracts.Select(c => c.Id).ToArray();
        var paid = contractIds.Length == 0
            ? new Dictionary<Guid, decimal>()
            : await db.Set<Instalment>().AsNoTracking()
                .Where(i => contractIds.Contains(i.ContractId))
                .GroupBy(i => i.ContractId)
                .Select(g => new { ContractId = g.Key, Paid = g.Sum(x => x.AmountPaid) })
                .ToDictionaryAsync(x => x.ContractId, x => x.Paid, cancellationToken);

        var lookup = await directory.ResolveAsync(
            contracts.Select(c => c.CustomerId),
            contracts.Select(c => c.DevelopmentId),
            contracts.Where(c => c.PlotId.HasValue).Select(c => c.PlotId!.Value),
            contracts.Where(c => c.SalesRepId.HasValue).Select(c => c.SalesRepId!.Value),
            cancellationToken);

        var items = contracts
            .Select(c => ContractMappings.ToListItem(c, lookup, paid.GetValueOrDefault(c.Id)))
            .ToArray();

        return new PagedResult<ContractListItemDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetContractQuery(Guid Id) : IQuery<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.read";
}

internal sealed class GetContractHandler(IApplicationDbContext db, SalesDirectory directory)
    : IQueryHandler<GetContractQuery, ContractDto>
{
    public async Task<ContractDto> Handle(GetContractQuery request, CancellationToken cancellationToken) =>
        await LoadDtoAsync(db, directory, request.Id, cancellationToken);

    internal static async Task<ContractDto> LoadDtoAsync(
        IApplicationDbContext db,
        SalesDirectory directory,
        Guid id,
        CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>().AsNoTracking()
            .Include(c => c.Lines)
            .Include(c => c.PaymentPlans).ThenInclude(p => p.Instalments)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Contract", id);

        var lookup = await directory.ResolveAsync(
            [contract.CustomerId],
            [contract.DevelopmentId],
            contract.PlotId is { } plot ? [plot] : [],
            contract.SalesRepId is { } rep ? [rep] : [],
            cancellationToken);

        return ContractMappings.ToDto(contract, lookup);
    }
}

public sealed record SubmitContractCommand(Guid Id) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.submit";
}

internal sealed class SubmitContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<SubmitContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(SubmitContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Submit(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

public sealed record ActivateContractCommand(Guid Id) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.activate";
}

internal sealed class ActivateContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    ISalesInventoryCoordinator inventory,
    IClock clock) : ICommandHandler<ActivateContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(ActivateContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Activate(clock.UtcNow);

        if (contract.PlotId is { } plotId)
        {
            await inventory.MarkSoldAsync(plotId, $"Contract {contract.Number} activated", cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

public sealed record SuspendContractCommand(Guid Id, string Reason) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.suspend";
}

internal sealed class SuspendContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<SuspendContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(SuspendContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Suspend(request.Reason, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

public sealed record ResumeContractCommand(Guid Id) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.resume";
}

internal sealed class ResumeContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<ResumeContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(ResumeContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Resume(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

public sealed record CancelContractCommand(Guid Id, string Reason) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.cancel";
}

internal sealed class CancelContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    ISalesInventoryCoordinator inventory,
    IClock clock) : ICommandHandler<CancelContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(CancelContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Cancel(request.Reason, clock.UtcNow);

        if (contract.PlotId is { } plotId)
        {
            await inventory.ReturnToMarketAsync(plotId, $"Contract {contract.Number} cancelled", cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

public sealed record CompleteContractCommand(Guid Id) : ICommand<ContractDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.contracts.complete";
}

internal sealed class CompleteContractHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<CompleteContractCommand, ContractDto>
{
    public async Task<ContractDto> Handle(CompleteContractCommand request, CancellationToken cancellationToken)
    {
        var contract = await ContractCommandSupport.LoadAsync(db, request.Id, cancellationToken);
        contract.Complete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await GetContractHandler.LoadDtoAsync(db, directory, request.Id, cancellationToken);
    }
}

internal static class ContractCommandSupport
{
    public static async Task<Contract> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Contract>()
            .Include(c => c.Lines)
            .Include(c => c.PaymentPlans).ThenInclude(p => p.Instalments)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Contract", id);
}
