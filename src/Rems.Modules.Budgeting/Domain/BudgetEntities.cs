using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Budgeting.Domain;

public enum BudgetStatus { Draft, Approved, Active, Closed, Cancelled }

public enum BudgetScope { Company, Development, Department, Project }

public enum BudgetLineType { Revenue, Expense, Capital }

/// <summary>A fiscal-year budget with planned lines by general-ledger account.</summary>
public sealed class Budget : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public BudgetScope Scope { get; set; } = BudgetScope.Company;
    public string? ScopeName { get; set; }
    public string Currency { get; set; } = "USD";
    public BudgetStatus Status { get; set; } = BudgetStatus.Draft;
    public string? Notes { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }

    public ICollection<BudgetLine> Lines { get; set; } = [];

    public static Budget Create(
        string number,
        string name,
        int fiscalYear,
        BudgetScope scope,
        string? scopeName,
        string currency,
        string? notes)
    {
        ValidateHeader(number, name, fiscalYear);

        return new Budget
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            FiscalYear = fiscalYear,
            Scope = scope,
            ScopeName = Clean(scopeName),
            Currency = NormaliseCurrency(currency),
            Status = BudgetStatus.Draft,
            Notes = Clean(notes)
        };
    }

    public void Update(
        string name,
        int fiscalYear,
        BudgetScope scope,
        string? scopeName,
        string currency,
        string? notes)
    {
        EnsureDraft("update");
        ValidateHeader(Number, name, fiscalYear);

        Name = name.Trim();
        FiscalYear = fiscalYear;
        Scope = scope;
        ScopeName = Clean(scopeName);
        Currency = NormaliseCurrency(currency);
        Notes = Clean(notes);
    }

    public void AddLine(BudgetLine line)
    {
        EnsureDraft("change lines");
        if (line.PlannedAmount <= 0)
            throw new DomainException("budget.line.amount", "A budget line must be greater than zero.");
        if (Lines.Any(l => string.Equals(l.AccountCode, line.AccountCode, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("budget.line.account.duplicate",
                "This account already has a line on the budget.");

        line.BudgetId = Id;
        Lines.Add(line);
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureDraft("change lines");
        var line = Lines.FirstOrDefault(l => l.Id == lineId)
            ?? throw new DomainException("budget.line.missing", "The budget line does not exist.");
        Lines.Remove(line);
    }

    public void Approve(DateTimeOffset now)
    {
        if (Status != BudgetStatus.Draft)
            throw new DomainException("budget.not_draft", "Only a draft budget can be approved.");
        if (Lines.Count == 0)
            throw new DomainException("budget.lines.required", "A budget needs at least one line before approval.");
        Status = BudgetStatus.Approved;
        ApprovedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status != BudgetStatus.Approved)
            throw new DomainException("budget.not_approved", "Only an approved budget can be activated.");
        Status = BudgetStatus.Active;
        ActivatedAt = now;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != BudgetStatus.Active)
            throw new DomainException("budget.not_active", "Only an active budget can be closed.");
        Status = BudgetStatus.Closed;
        ClosedAt = now;
    }

    public void Cancel()
    {
        if (Status is not (BudgetStatus.Draft or BudgetStatus.Approved or BudgetStatus.Active))
            throw new DomainException("budget.not_cancellable",
                "Only a draft, approved or active budget can be cancelled.");
        Status = BudgetStatus.Cancelled;
    }

    internal static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void EnsureDraft(string action)
    {
        if (Status != BudgetStatus.Draft)
            throw new DomainException("budget.locked", $"Only a draft budget can {action}.");
    }

    private static void ValidateHeader(string number, string name, int fiscalYear)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("budget.number.required", "A budget number is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("budget.name.required", "A budget name is required.");
        if (fiscalYear is < 2000 or > 2100)
            throw new DomainException("budget.year.invalid", "The fiscal year must be between 2000 and 2100.");
    }

    private static string NormaliseCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "USD" : value.Trim().ToUpperInvariant();
}

public sealed class BudgetLine : Entity
{
    public Guid BudgetId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public BudgetLineType LineType { get; set; } = BudgetLineType.Expense;
    public string? Description { get; set; }
    public decimal PlannedAmount { get; set; }
    public string? Notes { get; set; }

    public Budget? Budget { get; set; }

    public static BudgetLine Create(
        string accountCode,
        string accountName,
        BudgetLineType lineType,
        string? description,
        decimal plannedAmount,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(accountCode))
            throw new DomainException("budget.line.account.required", "A budget line needs a general-ledger account.");
        if (string.IsNullOrWhiteSpace(accountName))
            throw new DomainException("budget.line.account_name.required", "A budget line needs an account name.");
        if (plannedAmount <= 0)
            throw new DomainException("budget.line.amount", "A budget line must be greater than zero.");

        return new BudgetLine
        {
            AccountCode = accountCode.Trim().ToUpperInvariant(),
            AccountName = accountName.Trim(),
            LineType = lineType,
            Description = Budget.Clean(description),
            PlannedAmount = Budget.Round(plannedAmount),
            Notes = Budget.Clean(notes)
        };
    }

    public void Update(
        string accountCode,
        string accountName,
        BudgetLineType lineType,
        string? description,
        decimal plannedAmount,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(accountCode))
            throw new DomainException("budget.line.account.required", "A budget line needs a general-ledger account.");
        if (string.IsNullOrWhiteSpace(accountName))
            throw new DomainException("budget.line.account_name.required", "A budget line needs an account name.");
        if (plannedAmount <= 0)
            throw new DomainException("budget.line.amount", "A budget line must be greater than zero.");

        AccountCode = accountCode.Trim().ToUpperInvariant();
        AccountName = accountName.Trim();
        LineType = lineType;
        Description = Budget.Clean(description);
        PlannedAmount = Budget.Round(plannedAmount);
        Notes = Budget.Clean(notes);
    }
}
