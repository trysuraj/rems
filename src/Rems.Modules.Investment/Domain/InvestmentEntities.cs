using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Investment.Domain;

public enum InvestorType { Individual, Corporate, Institutional, Trust }

public enum InvestorStatus { Active, Inactive }

public enum InvestmentStatus { Draft, Open, Closed, Completed, Cancelled }

public enum CommitmentStatus { Active, Withdrawn, Completed }

public enum CallStatus { Draft, Issued, Settled, Cancelled }

public enum DistributionStatus { Draft, Approved, Paid, Cancelled }

public enum DistributionType { Income, Capital, Exit }

/// <summary>An investor that can commit capital to one or more investment vehicles.</summary>
public sealed class Investor : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public InvestorType Type { get; set; } = InvestorType.Individual;
    public InvestorStatus Status { get; set; } = InvestorStatus.Active;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Country { get; set; }
    public string? Notes { get; set; }

    public static Investor Create(
        string number,
        string name,
        InvestorType type,
        string? email,
        string? phone,
        string? country,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("investor.number.required", "An investor number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("investor.name.required", "An investor name is required.");

        return new Investor
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            Status = InvestorStatus.Active,
            Email = Clean(email),
            Phone = Clean(phone),
            Country = Clean(country),
            Notes = Clean(notes)
        };
    }

    public void Update(
        string name,
        InvestorType type,
        InvestorStatus status,
        string? email,
        string? phone,
        string? country,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("investor.name.required", "An investor name is required.");

        Name = name.Trim();
        Type = type;
        Status = status;
        Email = Clean(email);
        Phone = Clean(phone);
        Country = Clean(country);
        Notes = Clean(notes);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>A fund or vehicle that pools investor commitments and receives capital calls.</summary>
public sealed class InvestmentVehicle : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AssetClass { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public InvestmentStatus Status { get; set; } = InvestmentStatus.Draft;
    public DateOnly? OpenDate { get; set; }
    public DateOnly? CloseDate { get; set; }
    public string? Notes { get; set; }

    public static InvestmentVehicle Create(
        string number,
        string name,
        string assetClass,
        decimal targetAmount,
        string currency,
        DateOnly openDate,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("investment.number.required", "An investment number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("investment.name.required", "An investment name is required.");
        if (targetAmount <= 0)
            throw new DomainException("investment.target.invalid", "The target amount must be greater than zero.");

        return new InvestmentVehicle
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            AssetClass = CleanAssetClass(assetClass),
            TargetAmount = InvestmentMath.Round(targetAmount),
            Currency = NormaliseCurrency(currency),
            Status = InvestmentStatus.Draft,
            OpenDate = openDate,
            Notes = Investor.Clean(notes)
        };
    }

    public void Update(
        string name,
        string assetClass,
        decimal targetAmount,
        string currency,
        DateOnly? openDate,
        DateOnly? closeDate,
        InvestmentStatus status,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("investment.name.required", "An investment name is required.");
        if (targetAmount <= 0)
            throw new DomainException("investment.target.invalid", "The target amount must be greater than zero.");
        if (closeDate.HasValue && openDate.HasValue && closeDate < openDate)
            throw new DomainException("investment.dates.invalid", "The close date cannot precede the open date.");

        Name = name.Trim();
        AssetClass = CleanAssetClass(assetClass);
        TargetAmount = InvestmentMath.Round(targetAmount);
        Currency = NormaliseCurrency(currency);
        OpenDate = openDate;
        CloseDate = closeDate;
        Status = status;
        Notes = Investor.Clean(notes);
    }

    private static string CleanAssetClass(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Other" : value.Trim();

    private static string NormaliseCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "USD" : value.Trim().ToUpperInvariant();
}

/// <summary>An investor's pledged capital in one investment vehicle.</summary>
public sealed class Commitment : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid InvestorId { get; set; }
    public Guid InvestmentId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly CommittedOn { get; set; }
    public CommitmentStatus Status { get; set; } = CommitmentStatus.Active;
    public string? Notes { get; set; }

    public Investor? Investor { get; set; }
    public InvestmentVehicle? Investment { get; set; }

    public static Commitment Create(
        string number,
        Guid investorId,
        Guid investmentId,
        decimal amount,
        DateOnly committedOn,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("commitment.number.required", "A commitment number is required.");
        if (investorId == Guid.Empty)
            throw new DomainException("commitment.investor.required", "A commitment needs an investor.");
        if (investmentId == Guid.Empty)
            throw new DomainException("commitment.investment.required", "A commitment needs an investment.");
        if (amount <= 0)
            throw new DomainException("commitment.amount.invalid", "A commitment must be greater than zero.");

        return new Commitment
        {
            Number = number.Trim().ToUpperInvariant(),
            InvestorId = investorId,
            InvestmentId = investmentId,
            Amount = InvestmentMath.Round(amount),
            CommittedOn = committedOn,
            Status = CommitmentStatus.Active,
            Notes = Investor.Clean(notes)
        };
    }

    public void Withdraw()
    {
        if (Status != CommitmentStatus.Active)
            throw new DomainException("commitment.not_active", "Only an active commitment can be withdrawn.");
        Status = CommitmentStatus.Withdrawn;
    }

    public void Complete()
    {
        if (Status != CommitmentStatus.Active)
            throw new DomainException("commitment.not_active", "Only an active commitment can be completed.");
        Status = CommitmentStatus.Completed;
    }
}

/// <summary>A pro-rata request for capital from every active commitment in a vehicle.</summary>
public sealed class CapitalCall : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid InvestmentId { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public string? Purpose { get; set; }
    public CallStatus Status { get; set; } = CallStatus.Draft;
    public string? Notes { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }
    public DateTimeOffset? SettledAt { get; set; }

    public InvestmentVehicle? Investment { get; set; }
    public ICollection<CapitalCallLine> Lines { get; set; } = [];

    public static CapitalCall Create(
        string number,
        Guid investmentId,
        DateOnly date,
        DateOnly dueDate,
        decimal amount,
        string? purpose,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("call.number.required", "A capital call number is required.");
        if (investmentId == Guid.Empty)
            throw new DomainException("call.investment.required", "A capital call needs an investment.");
        if (amount <= 0)
            throw new DomainException("call.amount.invalid", "A capital call must be greater than zero.");
        if (dueDate < date)
            throw new DomainException("call.due_date.invalid", "The due date cannot precede the call date.");

        return new CapitalCall
        {
            Number = number.Trim().ToUpperInvariant(),
            InvestmentId = investmentId,
            Date = date,
            DueDate = dueDate,
            Amount = InvestmentMath.Round(amount),
            Purpose = Investor.Clean(purpose),
            Status = CallStatus.Draft,
            Notes = Investor.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<CapitalCallLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.CapitalCallId = Id;
            Lines.Add(line);
        }

        if (Lines.Count == 0)
            throw new DomainException("call.lines.required", "A capital call needs at least one allocation line.");

        var total = InvestmentMath.Round(Lines.Sum(l => l.Amount));
        if (total != Amount)
            throw new DomainException("call.lines.total",
                "The allocation lines must add up to the capital call amount.");
    }

    public void Issue(DateTimeOffset now)
    {
        if (Status != CallStatus.Draft)
            throw new DomainException("call.not_draft", "Only a draft capital call can be issued.");
        Status = CallStatus.Issued;
        IssuedAt = now;
    }

    public void Settle(DateTimeOffset now)
    {
        if (Status != CallStatus.Issued)
            throw new DomainException("call.not_issued", "Only an issued capital call can be settled.");
        Status = CallStatus.Settled;
        SettledAt = now;
    }

    public void Cancel()
    {
        if (Status is not (CallStatus.Draft or CallStatus.Issued))
            throw new DomainException("call.not_cancellable", "Only a draft or issued capital call can be cancelled.");
        Status = CallStatus.Cancelled;
    }
}

public sealed class CapitalCallLine : Entity
{
    public Guid CapitalCallId { get; set; }
    public Guid CommitmentId { get; set; }
    public decimal Amount { get; set; }

    public CapitalCall? CapitalCall { get; set; }

    public static CapitalCallLine Create(Guid commitmentId, decimal amount)
    {
        if (commitmentId == Guid.Empty)
            throw new DomainException("call.line.commitment", "A capital call line must reference a commitment.");
        if (amount <= 0)
            throw new DomainException("call.line.amount", "A capital call line must be greater than zero.");

        return new CapitalCallLine
        {
            CommitmentId = commitmentId,
            Amount = InvestmentMath.Round(amount)
        };
    }
}

/// <summary>A pro-rata payment of income, capital or exit proceeds to active commitments.</summary>
public sealed class Distribution : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid InvestmentId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public DistributionType Type { get; set; } = DistributionType.Income;
    public DistributionStatus Status { get; set; } = DistributionStatus.Draft;
    public string? Notes { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    public InvestmentVehicle? Investment { get; set; }
    public ICollection<DistributionLine> Lines { get; set; } = [];

    public static Distribution Create(
        string number,
        Guid investmentId,
        DateOnly date,
        decimal amount,
        DistributionType type,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("distribution.number.required", "A distribution number is required.");
        if (investmentId == Guid.Empty)
            throw new DomainException("distribution.investment.required", "A distribution needs an investment.");
        if (amount <= 0)
            throw new DomainException("distribution.amount.invalid", "A distribution must be greater than zero.");

        return new Distribution
        {
            Number = number.Trim().ToUpperInvariant(),
            InvestmentId = investmentId,
            Date = date,
            Amount = InvestmentMath.Round(amount),
            Type = type,
            Status = DistributionStatus.Draft,
            Notes = Investor.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<DistributionLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.DistributionId = Id;
            Lines.Add(line);
        }

        if (Lines.Count == 0)
            throw new DomainException("distribution.lines.required",
                "A distribution needs at least one allocation line.");

        var total = InvestmentMath.Round(Lines.Sum(l => l.Amount));
        if (total != Amount)
            throw new DomainException("distribution.lines.total",
                "The allocation lines must add up to the distribution amount.");
    }

    public void Approve(DateTimeOffset now)
    {
        if (Status != DistributionStatus.Draft)
            throw new DomainException("distribution.not_draft", "Only a draft distribution can be approved.");
        Status = DistributionStatus.Approved;
        ApprovedAt = now;
    }

    public void Pay(DateTimeOffset now)
    {
        if (Status != DistributionStatus.Approved)
            throw new DomainException("distribution.not_approved", "Only an approved distribution can be paid.");
        Status = DistributionStatus.Paid;
        PaidAt = now;
    }

    public void Cancel()
    {
        if (Status is not (DistributionStatus.Draft or DistributionStatus.Approved))
            throw new DomainException("distribution.not_cancellable",
                "Only a draft or approved distribution can be cancelled.");
        Status = DistributionStatus.Cancelled;
    }
}

public sealed class DistributionLine : Entity
{
    public Guid DistributionId { get; set; }
    public Guid CommitmentId { get; set; }
    public decimal Amount { get; set; }

    public Distribution? Distribution { get; set; }

    public static DistributionLine Create(Guid commitmentId, decimal amount)
    {
        if (commitmentId == Guid.Empty)
            throw new DomainException("distribution.line.commitment",
                "A distribution line must reference a commitment.");
        if (amount <= 0)
            throw new DomainException("distribution.line.amount",
                "A distribution line must be greater than zero.");

        return new DistributionLine
        {
            CommitmentId = commitmentId,
            Amount = InvestmentMath.Round(amount)
        };
    }
}

internal static class InvestmentMath
{
    public static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
