using Rems.Modules.Sales.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class QuoteTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static Quote NewQuote() => Quote.Create(
        "quo-2026-0001", Guid.NewGuid(), null, Guid.NewGuid(), null, "usd", 14,
        Guid.NewGuid(), "Terms", "Notes", Now);

    [Fact]
    public void Lines_carry_discount_and_tax_into_header_totals()
    {
        var quote = NewQuote();
        quote.ReplaceLines(
        [
            QuoteLine.Create("Plot A-01", QuoteLineType.Plot, Guid.NewGuid(), 2, 100m, 10m, 5m)
        ]);

        var line = Assert.Single(quote.Lines);
        Assert.Equal(200m, line.Quantity * line.UnitPrice);
        Assert.Equal(20m, line.DiscountAmount);
        Assert.Equal(5m, line.TaxAmount);
        Assert.Equal(185m, line.LineTotal);

        Assert.Equal(200m, quote.SubTotal);
        Assert.Equal(20m, quote.DiscountTotal);
        Assert.Equal(5m, quote.TaxTotal);
        Assert.Equal(185m, quote.Total);
    }

    [Fact]
    public void Create_normalises_number_currency_and_validity()
    {
        var quote = NewQuote();

        Assert.Equal("QUO-2026-0001", quote.Number);
        Assert.Equal("USD", quote.Currency);
        Assert.Equal(new DateOnly(2026, 6, 1), quote.Date);
        Assert.Equal(new DateOnly(2026, 6, 15), quote.ValidUntil);
        Assert.Equal(QuoteStatus.Draft, quote.Status);
    }

    [Fact]
    public void Quote_moves_through_send_accept_convert()
    {
        var quote = NewQuote();
        quote.ReplaceLines([QuoteLine.Create("Plot", QuoteLineType.Plot, null, 1, 500m, 0m, 0m)]);

        quote.Send(Now);
        Assert.Equal(QuoteStatus.Sent, quote.Status);
        Assert.Equal(Now, quote.SentAt);

        quote.Accept(Now.AddHours(1));
        Assert.Equal(QuoteStatus.Accepted, quote.Status);

        quote.Convert();
        Assert.Equal(QuoteStatus.Converted, quote.Status);
    }

    [Fact]
    public void Draft_quote_cannot_be_accepted()
    {
        var quote = NewQuote();

        var error = Assert.Throws<DomainException>(() => quote.Accept(Now));
        Assert.Equal("quote.not_sent", error.Code);
    }

    [Fact]
    public void Sending_an_empty_or_expired_quote_is_rejected()
    {
        var empty = NewQuote();
        Assert.Equal("quote.empty", Assert.Throws<DomainException>(() => empty.Send(Now)).Code);

        var expired = NewQuote();
        expired.ReplaceLines([QuoteLine.Create("Plot", QuoteLineType.Plot, null, 1, 500m, 0m, 0m)]);
        Assert.Equal("quote.expired", Assert.Throws<DomainException>(() => expired.Send(Now.AddDays(30))).Code);
    }
}

public class ContractLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static Contract NewContract(decimal value = 1_000m, decimal deposit = 100m)
    {
        var contract = Contract.Create(
            "ctr-2026-0001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null,
            ContractType.PlotSale, "usd", value, 0m, 0m, deposit, Guid.NewGuid(), null, null, Now);
        contract.ReplaceLines([ContractLine.Create("Plot", QuoteLineType.Plot, null, 1, value, 0m, 0m)]);
        return contract;
    }

    [Fact]
    public void Contract_moves_through_submit_activate_suspend_resume_complete()
    {
        var contract = NewContract();

        contract.Submit(Now);
        Assert.Equal(ContractStatus.PendingApproval, contract.Status);

        contract.Activate(Now);
        Assert.Equal(ContractStatus.Active, contract.Status);
        Assert.NotNull(contract.EffectiveDate);

        contract.Suspend("Customer dispute", Now);
        Assert.Equal(ContractStatus.Suspended, contract.Status);
        Assert.Equal("Customer dispute", contract.SuspensionReason);

        contract.Resume(Now);
        Assert.Equal(ContractStatus.Active, contract.Status);

        contract.Complete(Now);
        Assert.Equal(ContractStatus.Completed, contract.Status);
        Assert.NotNull(contract.CompletedAt);
    }

    [Fact]
    public void Cancelling_supersedes_an_active_payment_plan()
    {
        var contract = NewContract();
        var plan = PaymentPlan.Create(
            contract.Id, contract.ContractValue, 100m, 6, PaymentPlanFrequency.Monthly,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1), null, 0);
        plan.Activate();
        contract.PaymentPlans.Add(plan);

        contract.Cancel("Customer withdrew", Now);

        Assert.Equal(ContractStatus.Cancelled, contract.Status);
        Assert.Equal(PaymentPlanStatus.Superseded, plan.Status);
    }

    [Fact]
    public void Deposit_must_cover_the_agreed_amount_and_is_recorded_once()
    {
        var contract = NewContract(deposit: 100m);

        Assert.Equal("contract.deposit.short",
            Assert.Throws<DomainException>(() => contract.RecordDeposit(50m)).Code);

        contract.RecordDeposit(100m);
        Assert.True(contract.DepositPaid);

        Assert.Equal("contract.deposit.paid",
            Assert.Throws<DomainException>(() => contract.RecordDeposit(100m)).Code);
    }

    [Fact]
    public void Empty_contract_cannot_be_submitted_or_activated()
    {
        var contract = Contract.Create(
            "CTR-2026-0002", Guid.NewGuid(), Guid.NewGuid(), null, null, null,
            ContractType.PlotSale, "USD", 500m, 0m, 0m, 0m, null, null, null, Now);

        Assert.Equal("contract.empty", Assert.Throws<DomainException>(() => contract.Submit(Now)).Code);
        Assert.Equal("contract.empty", Assert.Throws<DomainException>(() => contract.Activate(Now)).Code);
    }
}

public class PaymentPlanTests
{
    private static readonly DateOnly Start = new(2026, 7, 1);

    [Fact]
    public void Schedule_allocates_the_financed_amount_across_instalments()
    {
        var plan = PaymentPlan.Create(
            Guid.NewGuid(), 12_000m, 2_000m, 10, PaymentPlanFrequency.Monthly,
            Start, new DateOnly(2026, 6, 1), null, 0);

        Assert.Equal(10_000m, plan.FinancedAmount);
        Assert.Equal(10, plan.Instalments.Count);
        Assert.Equal(10_000m, plan.TotalScheduled);
        Assert.All(plan.Instalments, i => Assert.Equal(1_000m, i.AmountDue));
        Assert.Equal(Start, plan.Instalments.First().DueDate);
        Assert.Equal(Start.AddMonths(9), plan.Instalments.Last().DueDate);
    }

    [Fact]
    public void Escalating_schedule_still_sums_to_the_financed_amount()
    {
        var plan = PaymentPlan.Create(
            Guid.NewGuid(), 10_000m, 0m, 8, PaymentPlanFrequency.Quarterly,
            Start, new DateOnly(2026, 6, 1), 5m, 3);

        Assert.Equal(10_000m, plan.TotalScheduled);
        Assert.True(plan.Instalments.Last().AmountDue > plan.Instalments.First().AmountDue);
    }

    [Fact]
    public void Deposit_must_be_below_the_contract_value()
    {
        Assert.Equal("plan.deposit.invalid", Assert.Throws<DomainException>(() =>
            PaymentPlan.Create(Guid.NewGuid(), 1_000m, 1_000m, 4, PaymentPlanFrequency.Monthly,
                Start, new DateOnly(2026, 6, 1), null, 0)).Code);
    }

    [Fact]
    public void Custom_frequency_is_not_generated()
    {
        Assert.Equal("plan.frequency.custom", Assert.Throws<DomainException>(() =>
            PaymentPlan.Create(Guid.NewGuid(), 1_000m, 100m, 4, PaymentPlanFrequency.Custom,
                Start, new DateOnly(2026, 6, 1), null, 0)).Code);
    }

    [Fact]
    public void Instalment_partial_then_full_payment_updates_status()
    {
        var plan = PaymentPlan.Create(
            Guid.NewGuid(), 1_000m, 0m, 4, PaymentPlanFrequency.Monthly,
            Start, new DateOnly(2026, 6, 1), null, 0);
        var instalment = plan.Instalments.First();
        var now = new DateTimeOffset(2026, 6, 20, 10, 0, 0, TimeSpan.Zero);

        instalment.RecordPayment(100m, now, "REF-1", "Bank", Guid.NewGuid());

        Assert.Equal(100m, instalment.AmountPaid);
        Assert.Equal(150m, instalment.Balance);
        Assert.Equal(InstalmentStatus.PartPaid, instalment.Status);
        Assert.Single(instalment.Payments);

        instalment.RecordPayment(150m, now, "REF-2", "Bank", Guid.NewGuid());

        Assert.Equal(0m, instalment.Balance);
        Assert.Equal(InstalmentStatus.Paid, instalment.Status);
        Assert.NotNull(instalment.PaidAt);
    }

    [Fact]
    public void Instalment_rejects_overpayment()
    {
        var plan = PaymentPlan.Create(
            Guid.NewGuid(), 1_000m, 0m, 4, PaymentPlanFrequency.Monthly,
            Start, new DateOnly(2026, 6, 1), null, 0);
        var instalment = plan.Instalments.First();

        Assert.Equal("instalment.payment.exceeds", Assert.Throws<DomainException>(() =>
            instalment.RecordPayment(500m, DateTimeOffset.UtcNow, null, null, null)).Code);
    }
}

public class SalesApprovalTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Discount_request_requires_a_reference_value_and_reason()
    {
        Assert.Equal("discount.reference.required", Assert.Throws<DomainException>(() =>
            DiscountRequest.Create(null, null, DiscountRequestType.Percent, 5m, "Loyalty", null, Now)).Code);

        Assert.Equal("discount.value.invalid", Assert.Throws<DomainException>(() =>
            DiscountRequest.Create(Guid.NewGuid(), null, DiscountRequestType.Amount, 0m, "Loyalty", null, Now)).Code);

        Assert.Equal("discount.percent.invalid", Assert.Throws<DomainException>(() =>
            DiscountRequest.Create(Guid.NewGuid(), null, DiscountRequestType.Percent, 150m, "Loyalty", null, Now)).Code);

        Assert.Equal("discount.reason.required", Assert.Throws<DomainException>(() =>
            DiscountRequest.Create(Guid.NewGuid(), null, DiscountRequestType.Amount, 100m, " ", null, Now)).Code);
    }

    [Fact]
    public void Discount_can_be_approved_once_and_records_the_decider()
    {
        var request = DiscountRequest.Create(
            Guid.NewGuid(), null, DiscountRequestType.Percent, 5m, "Loyalty", Guid.NewGuid(), Now);
        var approver = Guid.NewGuid();

        request.Approve(approver, "Within policy", Now.AddHours(2));

        Assert.Equal(DiscountRequestStatus.Approved, request.Status);
        Assert.Equal(approver, request.DecidedBy);
        Assert.Equal("Within policy", request.DecisionNotes);

        Assert.Equal("discount.not_pending",
            Assert.Throws<DomainException>(() => request.Approve(approver, null, Now)).Code);
    }

    [Fact]
    public void Development_target_needs_a_development_reference()
    {
        Assert.Equal("target.scope.required", Assert.Throws<DomainException>(() =>
            SalesTarget.Create("2026-Q3", new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30),
                SalesTargetScope.Development, "Palm Grove", null, 100_000m, 10, "USD", null)).Code);
    }

    [Fact]
    public void Target_covers_only_its_own_period()
    {
        var target = SalesTarget.Create("2026-Q3", new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30),
            SalesTargetScope.Team, "Sales team", null, 100_000m, 10, "usd", null);

        Assert.True(target.Covers(new DateOnly(2026, 8, 15)));
        Assert.False(target.Covers(new DateOnly(2026, 10, 1)));
        Assert.Equal("USD", target.Currency);
    }
}
