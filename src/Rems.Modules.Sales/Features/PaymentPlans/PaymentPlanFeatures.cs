using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Sales.Features.PaymentPlans;

public sealed record InstalmentDto(
    Guid Id,
    Guid ContractId,
    int Number,
    DateOnly DueDate,
    decimal AmountDue,
    decimal AmountPaid,
    decimal Balance,
    string Status,
    DateTimeOffset? PaidAt,
    bool LateFeeApplied,
    string? Notes);

public sealed record PaymentPlanDto(
    Guid Id,
    Guid ContractId,
    decimal DepositPercent,
    decimal DepositAmount,
    decimal FinancedAmount,
    int InstalmentCount,
    string Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays,
    string Status,
    decimal TotalScheduled,
    IReadOnlyList<InstalmentDto> Instalments,
    DateTimeOffset CreatedAt);

public sealed record PaymentPlanPreviewRowDto(int Number, DateOnly DueDate, decimal Amount);

public sealed record PaymentPlanPreviewDto(
    Guid ContractId,
    decimal ContractValue,
    decimal DepositAmount,
    decimal DepositPercent,
    decimal FinancedAmount,
    int InstalmentCount,
    string Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays,
    decimal TotalScheduled,
    IReadOnlyList<PaymentPlanPreviewRowDto> Rows);

public sealed record DepositResultDto(Guid ContractId, bool DepositPaid, decimal DepositAmount);

internal static class PaymentPlanMappings
{
    public static InstalmentDto ToDto(Instalment instalment) => new(
        instalment.Id,
        instalment.ContractId,
        instalment.Number,
        instalment.DueDate,
        instalment.AmountDue,
        instalment.AmountPaid,
        instalment.Balance,
        instalment.Status.ToString(),
        instalment.PaidAt,
        instalment.LateFeeApplied,
        instalment.Notes);

    public static PaymentPlanDto ToDto(PaymentPlan plan) => new(
        plan.Id,
        plan.ContractId,
        plan.DepositPercent,
        plan.DepositAmount,
        plan.FinancedAmount,
        plan.InstalmentCount,
        plan.Frequency.ToString(),
        plan.StartDate,
        plan.EscalationPercent,
        plan.GracePeriodDays,
        plan.Status.ToString(),
        plan.TotalScheduled,
        plan.Instalments.OrderBy(i => i.Number).Select(ToDto).ToArray(),
        plan.CreatedAt);
}

public sealed record GetPaymentPlanQuery(Guid ContractId) : IQuery<PaymentPlanDto?>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.payment-plans.read";
}

internal sealed class GetPaymentPlanHandler(IApplicationDbContext db)
    : IQueryHandler<GetPaymentPlanQuery, PaymentPlanDto?>
{
    public async Task<PaymentPlanDto?> Handle(GetPaymentPlanQuery request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>().AsNoTracking()
            .Include(c => c.PaymentPlans).ThenInclude(p => p.Instalments)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken)
            ?? throw new NotFoundException("Contract", request.ContractId);

        var plan = contract.CurrentPaymentPlan;
        return plan is null ? null : PaymentPlanMappings.ToDto(plan);
    }
}

public sealed record PreviewPaymentPlanQuery(
    Guid ContractId,
    decimal DepositAmount,
    int InstalmentCount,
    PaymentPlanFrequency Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays) : IQuery<PaymentPlanPreviewDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.payment-plans.preview";
}

internal sealed class PreviewPaymentPlanHandler(IApplicationDbContext db)
    : IQueryHandler<PreviewPaymentPlanQuery, PaymentPlanPreviewDto>
{
    public async Task<PaymentPlanPreviewDto> Handle(PreviewPaymentPlanQuery request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken)
            ?? throw new NotFoundException("Contract", request.ContractId);

        var plan = PaymentPlan.Create(
            contract.Id,
            contract.ContractValue,
            request.DepositAmount,
            request.InstalmentCount,
            request.Frequency,
            request.StartDate,
            contract.ContractDate,
            request.EscalationPercent,
            request.GracePeriodDays);

        return new PaymentPlanPreviewDto(
            contract.Id,
            contract.ContractValue,
            plan.DepositAmount,
            plan.DepositPercent,
            plan.FinancedAmount,
            plan.InstalmentCount,
            plan.Frequency.ToString(),
            plan.StartDate,
            plan.EscalationPercent,
            plan.GracePeriodDays,
            plan.TotalScheduled,
            plan.Instalments.OrderBy(i => i.Number)
                .Select(i => new PaymentPlanPreviewRowDto(i.Number, i.DueDate, i.AmountDue))
                .ToArray());
    }
}

public sealed record CreatePaymentPlanCommand(
    Guid ContractId,
    decimal DepositAmount,
    int InstalmentCount,
    PaymentPlanFrequency Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays) : ICommand<PaymentPlanDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.payment-plans.create";
}

internal sealed class CreatePaymentPlanValidator : AbstractValidator<CreatePaymentPlanCommand>
{
    public CreatePaymentPlanValidator()
    {
        RuleFor(x => x.DepositAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.InstalmentCount).InclusiveBetween(1, 240);
        RuleFor(x => x.GracePeriodDays).InclusiveBetween(0, 30);
        RuleFor(x => x.EscalationPercent).InclusiveBetween(0, 100).When(x => x.EscalationPercent.HasValue);
    }
}

internal sealed class CreatePaymentPlanHandler(IApplicationDbContext db)
    : ICommandHandler<CreatePaymentPlanCommand, PaymentPlanDto>
{
    public async Task<PaymentPlanDto> Handle(CreatePaymentPlanCommand request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>()
            .Include(c => c.PaymentPlans).ThenInclude(p => p.Instalments)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken)
            ?? throw new NotFoundException("Contract", request.ContractId);

        if (contract.Status is ContractStatus.Cancelled or ContractStatus.Completed or ContractStatus.Transferred)
            throw new ConflictException($"A contract in {contract.Status} cannot take a new payment plan.");

        var current = contract.CurrentPaymentPlan;
        if (current is not null && current.Instalments.Any(i => i.AmountPaid > 0))
            throw new ConflictException("The current plan already has payments; raise an amendment instead of replacing it.");

        foreach (var existing in contract.PaymentPlans.Where(p => p.Status != PaymentPlanStatus.Superseded))
        {
            existing.Supersede();
        }

        var plan = PaymentPlan.Create(
            contract.Id,
            contract.ContractValue,
            request.DepositAmount,
            request.InstalmentCount,
            request.Frequency,
            request.StartDate,
            contract.ContractDate,
            request.EscalationPercent,
            request.GracePeriodDays);

        if (contract.Status == ContractStatus.Active)
        {
            plan.Activate();
        }

        contract.PaymentPlans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);

        return PaymentPlanMappings.ToDto(plan);
    }
}

public sealed record RecordPaymentCommand(
    Guid ContractId,
    Guid InstalmentId,
    decimal Amount,
    string? Reference,
    string? Method) : ICommand<PaymentPlanDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.instalments.pay";
}

internal sealed class RecordPaymentValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Reference).MaximumLength(120);
        RuleFor(x => x.Method).MaximumLength(40);
    }
}

internal sealed class RecordPaymentHandler(
    IApplicationDbContext db,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<RecordPaymentCommand, PaymentPlanDto>
{
    public async Task<PaymentPlanDto> Handle(RecordPaymentCommand request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>()
            .Include(c => c.PaymentPlans).ThenInclude(p => p.Instalments).ThenInclude(i => i.Payments)
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken)
            ?? throw new NotFoundException("Contract", request.ContractId);

        if (contract.Status is ContractStatus.Cancelled or ContractStatus.Transferred)
            throw new ConflictException($"A contract in {contract.Status} cannot take payments.");

        var plan = contract.CurrentPaymentPlan
            ?? throw new ConflictException("Create a payment plan before recording instalment payments.");

        var instalment = plan.Instalments.FirstOrDefault(i => i.Id == request.InstalmentId)
            ?? throw new NotFoundException("Instalment", request.InstalmentId);

        instalment.RecordPayment(request.Amount, clock.UtcNow, request.Reference, request.Method, currentUser.UserId);
        await db.SaveChangesAsync(cancellationToken);

        return PaymentPlanMappings.ToDto(plan);
    }
}

public sealed record RecordDepositCommand(Guid ContractId, decimal Amount) : ICommand<DepositResultDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.instalments.pay";
}

internal sealed class RecordDepositValidator : AbstractValidator<RecordDepositCommand>
{
    public RecordDepositValidator() => RuleFor(x => x.Amount).GreaterThan(0);
}

internal sealed class RecordDepositHandler(IApplicationDbContext db)
    : ICommandHandler<RecordDepositCommand, DepositResultDto>
{
    public async Task<DepositResultDto> Handle(RecordDepositCommand request, CancellationToken cancellationToken)
    {
        var contract = await db.Set<Contract>()
            .FirstOrDefaultAsync(c => c.Id == request.ContractId, cancellationToken)
            ?? throw new NotFoundException("Contract", request.ContractId);

        contract.RecordDeposit(request.Amount);
        await db.SaveChangesAsync(cancellationToken);

        return new DepositResultDto(contract.Id, contract.DepositPaid, contract.DepositAmount);
    }
}
