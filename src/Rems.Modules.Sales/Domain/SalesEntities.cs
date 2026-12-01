using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Sales.Domain;

public enum QuoteStatus { Draft, Sent, Accepted, Rejected, Expired, Converted }

public enum QuoteLineType { Plot, Unit, Service, Fee, Discount }

public enum ContractType { PlotSale, UnitSale, OffPlan, Resale, LeaseToOwn }

public enum ContractStatus { Draft, PendingApproval, Active, Suspended, Completed, Cancelled, Transferred }

public enum PaymentPlanFrequency { Monthly, Quarterly, BiAnnual, Annual, Custom }

public enum PaymentPlanStatus { Draft, Active, Completed, Defaulted, Superseded }

public enum InstalmentStatus { Pending, Due, PartPaid, Paid, Overdue, Waived, Cancelled }

public enum SalesTargetScope { Rep, Team, Branch, Development }

public enum DiscountRequestType { Percent, Amount }

public enum DiscountRequestStatus { Pending, Approved, Rejected, Cancelled }

/// <summary>
/// Priced offer sent to a customer or lead. Lines carry the price build-up and the
/// aggregate keeps the header totals in sync so lists and PDFs never disagree.
/// </summary>
public sealed class Quote : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public Guid? LeadId { get; set; }
    public Guid DevelopmentId { get; set; }
    public Guid? PlotId { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly ValidUntil { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public QuoteStatus Status { get; set; } = QuoteStatus.Draft;
    public Guid? SalesRepId { get; set; }
    public string? Terms { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public string? RejectionReason { get; set; }

    public ICollection<QuoteLine> Lines { get; set; } = [];

    public static Quote Create(
        string number,
        Guid? customerId,
        Guid? leadId,
        Guid developmentId,
        Guid? plotId,
        string currency,
        int validDays,
        Guid? salesRepId,
        string? terms,
        string? notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number)) throw new DomainException("quote.number.required", "Quote number is required.");
        if (customerId is null && leadId is null)
            throw new DomainException("quote.party.required", "A quote needs a customer or a lead.");
        if (developmentId == Guid.Empty)
            throw new DomainException("quote.development.required", "A quote needs a development.");
        if (validDays is < 1 or > 120)
            throw new DomainException("quote.validity.invalid", "Quote validity must be between 1 and 120 days.");

        var date = DateOnly.FromDateTime(now.UtcDateTime);
        return new Quote
        {
            Number = number.Trim().ToUpperInvariant(),
            CustomerId = customerId,
            LeadId = leadId,
            DevelopmentId = developmentId,
            PlotId = plotId,
            Date = date,
            ValidUntil = date.AddDays(validDays),
            Currency = NormaliseCurrency(currency),
            Status = QuoteStatus.Draft,
            SalesRepId = salesRepId,
            Terms = Clean(terms),
            Notes = Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<QuoteLine> lines)
    {
        Lines.Clear();
        var order = 0;
        foreach (var line in lines)
        {
            line.QuoteId = Id;
            line.SortOrder = order++;
            Lines.Add(line);
        }

        Recalculate();
    }

    public void Recalculate()
    {
        SubTotal = Round(Lines.Sum(l => l.Quantity * l.UnitPrice));
        DiscountTotal = Round(Lines.Sum(l => l.DiscountAmount));
        TaxTotal = Round(Lines.Sum(l => l.TaxAmount));
        Total = Round(SubTotal - DiscountTotal + TaxTotal);
        if (Total < 0)
            throw new DomainException("quote.total.invalid", "A quote total cannot be negative.");
    }

    public bool IsExpired(DateTimeOffset now) =>
        ValidUntil < DateOnly.FromDateTime(now.UtcDateTime);

    public void Send(DateTimeOffset now)
    {
        if (Status != QuoteStatus.Draft)
            throw new DomainException("quote.not_draft", "Only a draft quote can be sent.");
        if (Lines.Count == 0)
            throw new DomainException("quote.empty", "Add at least one line before sending the quote.");
        if (IsExpired(now))
            throw new DomainException("quote.expired", "This quote has expired; re-price it before sending.");

        Status = QuoteStatus.Sent;
        SentAt = now;
    }

    public void Accept(DateTimeOffset now)
    {
        if (Status != QuoteStatus.Sent)
            throw new DomainException("quote.not_sent", "Only a sent quote can be accepted.");
        if (IsExpired(now))
            throw new DomainException("quote.expired", "This quote has expired; re-price it before acceptance.");

        Status = QuoteStatus.Accepted;
        AcceptedAt = now;
    }

    public void Reject(string reason, DateTimeOffset now)
    {
        if (Status is not (QuoteStatus.Draft or QuoteStatus.Sent))
            throw new DomainException("quote.not_open", "Only a draft or sent quote can be rejected.");

        Status = QuoteStatus.Rejected;
        RejectionReason = Clean(reason) ?? "Rejected by the customer.";
    }

    public void Expire()
    {
        if (Status is QuoteStatus.Draft or QuoteStatus.Sent)
            Status = QuoteStatus.Expired;
    }

    public void Convert()
    {
        if (Status != QuoteStatus.Accepted)
            throw new DomainException("quote.not_accepted", "Only an accepted quote can become a contract.");

        Status = QuoteStatus.Converted;
    }

    internal static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string NormaliseCurrency(string? currency) =>
        string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class QuoteLine : Entity
{
    public Guid QuoteId { get; set; }
    public string Description { get; set; } = string.Empty;
    public QuoteLineType ItemType { get; set; } = QuoteLineType.Plot;
    public Guid? ReferenceId { get; set; }
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int SortOrder { get; set; }
    public Quote? Quote { get; set; }

    public static QuoteLine Create(
        string description,
        QuoteLineType itemType,
        Guid? referenceId,
        decimal quantity,
        decimal unitPrice,
        decimal discountPercent,
        decimal taxAmount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("quote.line.description", "A quote line needs a description.");
        if (quantity <= 0)
            throw new DomainException("quote.line.quantity", "A quote line quantity must be greater than zero.");
        if (unitPrice < 0)
            throw new DomainException("quote.line.price", "A quote line price cannot be negative.");
        if (discountPercent is < 0 or > 100)
            throw new DomainException("quote.line.discount", "A discount percentage must be between 0 and 100.");
        if (taxAmount < 0)
            throw new DomainException("quote.line.tax", "Tax cannot be negative.");

        var gross = Quote.Round(quantity * unitPrice);
        var discount = Quote.Round(gross * discountPercent / 100m);
        var tax = Quote.Round(taxAmount);

        return new QuoteLine
        {
            Description = description.Trim(),
            ItemType = itemType,
            ReferenceId = referenceId,
            Quantity = quantity,
            UnitPrice = unitPrice,
            DiscountPercent = discountPercent,
            DiscountAmount = discount,
            TaxAmount = tax,
            LineTotal = Quote.Round(gross - discount + tax)
        };
    }
}

/// <summary>Legally binding sale agreement. A plot can only carry one live contract.</summary>
public sealed class Contract : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid DevelopmentId { get; set; }
    public Guid? PlotId { get; set; }
    public Guid? QuoteId { get; set; }
    public Guid? ReservationId { get; set; }
    public ContractType Type { get; set; } = ContractType.PlotSale;
    public ContractStatus Status { get; set; } = ContractStatus.Draft;
    public DateOnly ContractDate { get; set; }
    public DateOnly? EffectiveDate { get; set; }
    public DateOnly? CompletionDate { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal ContractValue { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal DepositAmount { get; set; }
    public bool DepositPaid { get; set; }
    public Guid? SalesRepId { get; set; }
    public string? Terms { get; set; }
    public string? SpecialConditions { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? SignedAt { get; set; }
    public bool SignedByCustomer { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? SuspendedAt { get; set; }
    public string? SuspensionReason { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public ICollection<ContractLine> Lines { get; set; } = [];
    public ICollection<PaymentPlan> PaymentPlans { get; set; } = [];

    public static Contract Create(
        string number,
        Guid customerId,
        Guid developmentId,
        Guid? plotId,
        Guid? quoteId,
        Guid? reservationId,
        ContractType type,
        string currency,
        decimal contractValue,
        decimal discountTotal,
        decimal taxTotal,
        decimal depositAmount,
        Guid? salesRepId,
        string? terms,
        string? specialConditions,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number)) throw new DomainException("contract.number.required", "Contract number is required.");
        if (customerId == Guid.Empty) throw new DomainException("contract.customer.required", "A contract needs a customer.");
        if (developmentId == Guid.Empty) throw new DomainException("contract.development.required", "A contract needs a development.");
        if (contractValue <= 0) throw new DomainException("contract.value.invalid", "Contract value must be greater than zero.");
        if (discountTotal < 0) throw new DomainException("contract.discount.invalid", "Discount cannot be negative.");
        if (taxTotal < 0) throw new DomainException("contract.tax.invalid", "Tax cannot be negative.");
        if (depositAmount < 0 || depositAmount > contractValue)
            throw new DomainException("contract.deposit.invalid", "The deposit must be between zero and the contract value.");

        return new Contract
        {
            Number = number.Trim().ToUpperInvariant(),
            CustomerId = customerId,
            DevelopmentId = developmentId,
            PlotId = plotId,
            QuoteId = quoteId,
            ReservationId = reservationId,
            Type = type,
            Status = ContractStatus.Draft,
            ContractDate = DateOnly.FromDateTime(now.UtcDateTime),
            Currency = Quote.NormaliseCurrency(currency),
            ContractValue = contractValue,
            DiscountTotal = discountTotal,
            TaxTotal = taxTotal,
            DepositAmount = depositAmount,
            SalesRepId = salesRepId,
            Terms = Quote.Clean(terms),
            SpecialConditions = Quote.Clean(specialConditions)
        };
    }

    public void ReplaceLines(IEnumerable<ContractLine> lines)
    {
        Lines.Clear();
        var order = 0;
        foreach (var line in lines)
        {
            line.ContractId = Id;
            line.SortOrder = order++;
            Lines.Add(line);
        }
    }

    public PaymentPlan? CurrentPaymentPlan =>
        PaymentPlans.Where(p => p.Status != PaymentPlanStatus.Superseded)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefault();

    public void Submit(DateTimeOffset now)
    {
        if (Status != ContractStatus.Draft)
            throw new DomainException("contract.not_draft", "Only a draft contract can be submitted.");
        if (Lines.Count == 0)
            throw new DomainException("contract.empty", "Add at least one line before submitting the contract.");

        Status = ContractStatus.PendingApproval;
        SubmittedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status is not (ContractStatus.Draft or ContractStatus.PendingApproval))
            throw new DomainException("contract.not_activatable", $"A contract in {Status} cannot be activated.");
        if (Lines.Count == 0)
            throw new DomainException("contract.empty", "Add at least one line before activating the contract.");

        Status = ContractStatus.Active;
        ActivatedAt = now;
        EffectiveDate = DateOnly.FromDateTime(now.UtcDateTime);

        foreach (var plan in PaymentPlans.Where(p => p.Status == PaymentPlanStatus.Draft))
        {
            plan.Activate();
        }
    }

    public void Suspend(string reason, DateTimeOffset now)
    {
        if (Status != ContractStatus.Active)
            throw new DomainException("contract.not_active", "Only an active contract can be suspended.");

        Status = ContractStatus.Suspended;
        SuspendedAt = now;
        SuspensionReason = Quote.Clean(reason) ?? "Suspended.";
    }

    public void Resume(DateTimeOffset now)
    {
        if (Status != ContractStatus.Suspended)
            throw new DomainException("contract.not_suspended", "Only a suspended contract can be resumed.");

        Status = ContractStatus.Active;
        SuspendedAt = null;
        SuspensionReason = null;
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        if (Status is ContractStatus.Cancelled or ContractStatus.Completed or ContractStatus.Transferred)
            throw new DomainException("contract.not_cancellable", $"A contract in {Status} cannot be cancelled.");

        Status = ContractStatus.Cancelled;
        CancelledAt = now;
        CancellationReason = Quote.Clean(reason) ?? "Cancelled.";

        foreach (var plan in PaymentPlans.Where(p => p.Status is PaymentPlanStatus.Draft or PaymentPlanStatus.Active))
        {
            plan.Supersede();
        }
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != ContractStatus.Active)
            throw new DomainException("contract.not_active", "Only an active contract can be completed.");

        Status = ContractStatus.Completed;
        CompletedAt = now;
        CompletionDate = DateOnly.FromDateTime(now.UtcDateTime);

        foreach (var plan in PaymentPlans.Where(p => p.Status == PaymentPlanStatus.Active))
        {
            plan.Complete();
        }
    }

    public void RecordDeposit(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("contract.deposit.invalid", "A deposit payment must be greater than zero.");
        if (amount < DepositAmount)
            throw new DomainException("contract.deposit.short",
                $"The deposit is {DepositAmount:N2}; received {amount:N2}.");
        if (DepositPaid)
            throw new DomainException("contract.deposit.paid", "The deposit has already been recorded.");

        DepositPaid = true;
    }
}

public sealed class ContractLine : Entity
{
    public Guid ContractId { get; set; }
    public string Description { get; set; } = string.Empty;
    public QuoteLineType ItemType { get; set; } = QuoteLineType.Plot;
    public Guid? ReferenceId { get; set; }
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int SortOrder { get; set; }
    public Contract? Contract { get; set; }

    public static ContractLine Create(
        string description,
        QuoteLineType itemType,
        Guid? referenceId,
        decimal quantity,
        decimal unitPrice,
        decimal discount,
        decimal taxAmount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("contract.line.description", "A contract line needs a description.");
        if (quantity <= 0)
            throw new DomainException("contract.line.quantity", "A contract line quantity must be greater than zero.");
        if (unitPrice < 0 || discount < 0 || taxAmount < 0)
            throw new DomainException("contract.line.amount", "Contract line amounts cannot be negative.");

        var gross = Quote.Round(quantity * unitPrice);
        if (discount > gross)
            throw new DomainException("contract.line.discount", "A line discount cannot exceed the line value.");

        return new ContractLine
        {
            Description = description.Trim(),
            ItemType = itemType,
            ReferenceId = referenceId,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Discount = discount,
            TaxAmount = taxAmount,
            LineTotal = Quote.Round(gross - discount + taxAmount)
        };
    }
}

/// <summary>
/// Deposit plus instalment schedule. Multiple versions may exist on a contract; only the
/// latest non-superseded plan is current, so amendments preserve history.
/// </summary>
public sealed class PaymentPlan : AggregateRoot
{
    public Guid ContractId { get; set; }
    public decimal DepositPercent { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal FinancedAmount { get; set; }
    public int InstalmentCount { get; set; }
    public PaymentPlanFrequency Frequency { get; set; } = PaymentPlanFrequency.Monthly;
    public DateOnly StartDate { get; set; }
    public decimal? EscalationPercent { get; set; }
    public int GracePeriodDays { get; set; }
    public PaymentPlanStatus Status { get; set; } = PaymentPlanStatus.Draft;
    public decimal TotalScheduled { get; set; }

    public Contract? Contract { get; set; }
    public ICollection<Instalment> Instalments { get; set; } = [];

    public static PaymentPlan Create(
        Guid contractId,
        decimal contractValue,
        decimal depositAmount,
        int instalmentCount,
        PaymentPlanFrequency frequency,
        DateOnly startDate,
        DateOnly contractDate,
        decimal? escalationPercent,
        int gracePeriodDays)
    {
        if (contractValue <= 0)
            throw new DomainException("plan.value.invalid", "The contract value must be greater than zero.");
        if (depositAmount < 0 || depositAmount >= contractValue)
            throw new DomainException("plan.deposit.invalid", "The deposit must be at least zero and below the contract value.");
        if (instalmentCount is < 1 or > 240)
            throw new DomainException("plan.count.invalid", "Instalment count must be between 1 and 240.");
        if (frequency == PaymentPlanFrequency.Custom)
            throw new DomainException("plan.frequency.custom", "Custom schedules are not generated automatically.");
        if (startDate < contractDate)
            throw new DomainException("plan.start.invalid", "The first instalment cannot fall before the contract date.");
        if (escalationPercent is < 0 or > 100)
            throw new DomainException("plan.escalation.invalid", "Escalation must be between 0 and 100 percent.");
        if (gracePeriodDays is < 0 or > 30)
            throw new DomainException("plan.grace.invalid", "Grace period must be between 0 and 30 days.");

        var financed = Quote.Round(contractValue - depositAmount);
        if (financed <= 0)
            throw new DomainException("plan.financed.invalid", "There is nothing to finance.");

        var plan = new PaymentPlan
        {
            ContractId = contractId,
            DepositAmount = Quote.Round(depositAmount),
            DepositPercent = Quote.Round(depositAmount / contractValue * 100m),
            FinancedAmount = financed,
            InstalmentCount = instalmentCount,
            Frequency = frequency,
            StartDate = startDate,
            EscalationPercent = escalationPercent,
            GracePeriodDays = gracePeriodDays,
            Status = PaymentPlanStatus.Draft
        };

        foreach (var row in BuildSchedule(financed, instalmentCount, frequency, startDate, escalationPercent))
        {
            plan.Instalments.Add(new Instalment
            {
                PaymentPlanId = plan.Id,
                ContractId = contractId,
                Number = row.Number,
                DueDate = row.DueDate,
                AmountDue = row.Amount,
                Status = InstalmentStatus.Pending
            });
        }

        plan.TotalScheduled = Quote.Round(plan.Instalments.Sum(i => i.AmountDue));
        return plan;
    }

    public static IReadOnlyList<ScheduleRow> BuildSchedule(
        decimal financed,
        int instalmentCount,
        PaymentPlanFrequency frequency,
        DateOnly startDate,
        decimal? escalationPercent)
    {
        if (instalmentCount < 1)
            throw new DomainException("plan.count.invalid", "Instalment count must be at least one.");

        var step = MonthsFor(frequency);
        var escalation = escalationPercent ?? 0m;
        if (escalation < 0 || escalation > 100)
            throw new DomainException("plan.escalation.invalid", "Escalation must be between 0 and 100 percent.");

        var weights = new decimal[instalmentCount];
        var weight = 1m;
        for (var i = 0; i < instalmentCount; i++)
        {
            weights[i] = weight;
            weight *= 1m + escalation / 100m;
        }

        var totalWeight = weights.Sum();
        var amounts = new decimal[instalmentCount];
        var allocated = 0m;
        for (var i = 0; i < instalmentCount - 1; i++)
        {
            amounts[i] = Quote.Round(financed * weights[i] / totalWeight);
            allocated += amounts[i];
        }

        amounts[^1] = Quote.Round(financed - allocated);

        if (amounts[^1] < 0)
        {
            var largest = Array.IndexOf(amounts[..^1], amounts[..^1].Max());
            amounts[largest] = Quote.Round(amounts[largest] + amounts[^1]);
            amounts[^1] = 0m;
        }

        var rows = new List<ScheduleRow>(instalmentCount);
        for (var i = 0; i < instalmentCount; i++)
        {
            rows.Add(new ScheduleRow(i + 1, startDate.AddMonths(step * i), amounts[i]));
        }

        return rows;
    }

    public void Activate() => Status = PaymentPlanStatus.Active;

    public void Complete() => Status = PaymentPlanStatus.Completed;

    public void Supersede() => Status = PaymentPlanStatus.Superseded;

    public void MarkDefaulted() => Status = PaymentPlanStatus.Defaulted;

    public void RecalculateTotals() => TotalScheduled = Quote.Round(Instalments.Sum(i => i.AmountDue));

    public static int MonthsFor(PaymentPlanFrequency frequency) => frequency switch
    {
        PaymentPlanFrequency.Monthly => 1,
        PaymentPlanFrequency.Quarterly => 3,
        PaymentPlanFrequency.BiAnnual => 6,
        PaymentPlanFrequency.Annual => 12,
        _ => throw new DomainException("plan.frequency.custom", "Custom schedules need explicit due dates.")
    };

    public sealed record ScheduleRow(int Number, DateOnly DueDate, decimal Amount);
}

public sealed class Instalment : Entity
{
    public Guid PaymentPlanId { get; set; }
    public Guid ContractId { get; set; }
    public int Number { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal AmountDue { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Balance => decimal.Round(AmountDue - AmountPaid, 2, MidpointRounding.AwayFromZero);
    public InstalmentStatus Status { get; set; } = InstalmentStatus.Pending;
    public DateTimeOffset? PaidAt { get; set; }
    public bool LateFeeApplied { get; set; }
    public string? Notes { get; set; }

    public PaymentPlan? PaymentPlan { get; set; }
    public ICollection<InstalmentPayment> Payments { get; set; } = [];

    public void RecordPayment(decimal amount, DateTimeOffset now, string? reference, string? method, Guid? recordedBy)
    {
        if (Status is InstalmentStatus.Paid or InstalmentStatus.Waived or InstalmentStatus.Cancelled)
            throw new DomainException("instalment.not_payable", $"This instalment is {Status} and cannot take a payment.");
        if (amount <= 0)
            throw new DomainException("instalment.payment.invalid", "A payment must be greater than zero.");
        if (amount > Balance)
            throw new DomainException("instalment.payment.exceeds", $"The payment exceeds the outstanding balance of {Balance:N2}.");

        AmountPaid = decimal.Round(AmountPaid + amount, 2, MidpointRounding.AwayFromZero);
        Payments.Add(new InstalmentPayment
        {
            InstalmentId = Id,
            Amount = amount,
            PaidAt = now,
            Reference = Quote.Clean(reference),
            Method = Quote.Clean(method),
            RecordedBy = recordedBy
        });

        RefreshStatus(now);
    }

    public void Waive(string? notes)
    {
        if (Status == InstalmentStatus.Paid)
            throw new DomainException("instalment.not_waivable", "A paid instalment cannot be waived.");

        Status = InstalmentStatus.Waived;
        Notes = Quote.Clean(notes);
    }

    public void RefreshStatus(DateTimeOffset now)
    {
        if (Status is InstalmentStatus.Waived or InstalmentStatus.Cancelled) return;

        var today = DateOnly.FromDateTime(now.UtcDateTime);

        if (Balance <= 0)
        {
            Status = InstalmentStatus.Paid;
            PaidAt ??= now;
        }
        else if (DueDate < today)
        {
            Status = InstalmentStatus.Overdue;
        }
        else if (AmountPaid > 0)
        {
            Status = InstalmentStatus.PartPaid;
        }
        else if (DueDate == today)
        {
            Status = InstalmentStatus.Due;
        }
        else
        {
            Status = InstalmentStatus.Pending;
        }
    }
}

public sealed class InstalmentPayment : Entity
{
    public Guid InstalmentId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset PaidAt { get; set; }
    public string? Reference { get; set; }
    public string? Method { get; set; }
    public Guid? RecordedBy { get; set; }
    public Instalment? Instalment { get; set; }
}

/// <summary>Period target used by the sales dashboard and leaderboard.</summary>
public sealed class SalesTarget : AggregateRoot
{
    public string Period { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public SalesTargetScope Scope { get; set; } = SalesTargetScope.Team;
    public string ScopeName { get; set; } = string.Empty;
    public Guid? ScopeReferenceId { get; set; }
    public decimal TargetAmount { get; set; }
    public int TargetUnits { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Notes { get; set; }

    public static SalesTarget Create(
        string period,
        DateOnly periodStart,
        DateOnly periodEnd,
        SalesTargetScope scope,
        string scopeName,
        Guid? scopeReferenceId,
        decimal targetAmount,
        int targetUnits,
        string currency,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(period))
            throw new DomainException("target.period.required", "A target needs a period label.");
        if (periodEnd <= periodStart)
            throw new DomainException("target.period.invalid", "The period end must be after the start.");
        if (scopeReferenceId is null && scope is SalesTargetScope.Rep or SalesTargetScope.Development)
            throw new DomainException("target.scope.required", "This target scope needs a reference.");
        if (targetAmount < 0 || targetUnits < 0)
            throw new DomainException("target.amount.invalid", "Target values cannot be negative.");

        return new SalesTarget
        {
            Period = period.Trim(),
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Scope = scope,
            ScopeName = string.IsNullOrWhiteSpace(scopeName) ? scope.ToString() : scopeName.Trim(),
            ScopeReferenceId = scopeReferenceId,
            TargetAmount = targetAmount,
            TargetUnits = targetUnits,
            Currency = Quote.NormaliseCurrency(currency),
            Notes = Quote.Clean(notes)
        };
    }

    public bool Covers(DateOnly date) => date >= PeriodStart && date <= PeriodEnd;
}

/// <summary>Manual discount approval record; the amount is applied to the quote or contract.</summary>
public sealed class DiscountRequest : AggregateRoot
{
    public Guid? QuoteId { get; set; }
    public Guid? ContractId { get; set; }
    public DiscountRequestType Type { get; set; } = DiscountRequestType.Percent;
    public decimal Value { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DiscountRequestStatus Status { get; set; } = DiscountRequestStatus.Pending;
    public Guid? RequestedBy { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNotes { get; set; }

    public static DiscountRequest Create(
        Guid? quoteId,
        Guid? contractId,
        DiscountRequestType type,
        decimal value,
        string reason,
        Guid? requestedBy,
        DateTimeOffset now)
    {
        if (quoteId is null && contractId is null)
            throw new DomainException("discount.reference.required", "A discount request needs a quote or contract.");
        if (value <= 0)
            throw new DomainException("discount.value.invalid", "A discount must be greater than zero.");
        if (type == DiscountRequestType.Percent && value > 100)
            throw new DomainException("discount.percent.invalid", "A percentage discount cannot exceed 100.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("discount.reason.required", "A discount reason is required.");

        return new DiscountRequest
        {
            QuoteId = quoteId,
            ContractId = contractId,
            Type = type,
            Value = value,
            Reason = reason.Trim(),
            Status = DiscountRequestStatus.Pending,
            RequestedBy = requestedBy,
            RequestedAt = now
        };
    }

    public void Approve(Guid? by, string? notes, DateTimeOffset now)
    {
        if (Status != DiscountRequestStatus.Pending)
            throw new DomainException("discount.not_pending", "Only a pending discount request can be approved.");

        Status = DiscountRequestStatus.Approved;
        DecidedBy = by;
        DecidedAt = now;
        DecisionNotes = Quote.Clean(notes);
    }

    public void Reject(Guid? by, string? notes, DateTimeOffset now)
    {
        if (Status != DiscountRequestStatus.Pending)
            throw new DomainException("discount.not_pending", "Only a pending discount request can be rejected.");

        Status = DiscountRequestStatus.Rejected;
        DecidedBy = by;
        DecidedAt = now;
        DecisionNotes = Quote.Clean(notes);
    }

    public void Cancel()
    {
        if (Status == DiscountRequestStatus.Pending)
            Status = DiscountRequestStatus.Cancelled;
    }
}
