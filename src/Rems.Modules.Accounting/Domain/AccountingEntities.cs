using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Accounting.Domain;

public enum AccountType { Asset, Liability, Equity, Revenue, Expense }

public enum JournalStatus { Draft, Posted }

public enum InvoiceLifecycle { Draft, Issued, Void }

public enum PaymentMethod { BankTransfer, Cash, Cheque, Card, Other }

/// <summary>
/// A line in the chart of accounts. Codes are stable; renaming an account does not
/// rewrite history because journal lines keep a code/name snapshot.
/// </summary>
public sealed class GlAccount : AggregateRoot
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; } = AccountType.Asset;
    public string? Description { get; set; }
    public string? ParentCode { get; set; }
    public bool IsPostable { get; set; } = true;
    public bool IsActive { get; set; } = true;

    public bool IsDebitNormal => Type is AccountType.Asset or AccountType.Expense;

    public static GlAccount Create(
        string code,
        string name,
        AccountType type,
        string? description,
        string? parentCode,
        bool isPostable)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("account.code.required", "An account code is required.");
        if (code.Trim().Length > 20)
            throw new DomainException("account.code.length", "An account code cannot exceed 20 characters.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("account.name.required", "An account name is required.");

        return new GlAccount
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            Description = Clean(description),
            ParentCode = Clean(parentCode)?.ToUpperInvariant(),
            IsPostable = isPostable,
            IsActive = true
        };
    }

    public void Update(string name, string? description, string? parentCode, bool isPostable, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("account.name.required", "An account name is required.");

        Name = name.Trim();
        Description = Clean(description);
        ParentCode = Clean(parentCode)?.ToUpperInvariant();
        IsPostable = isPostable;
        IsActive = isActive;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// Double-entry journal. A journal is posted once; posted journals are immutable so the
/// audit trail and trial balance stay reproducible.
/// </summary>
public sealed class JournalEntry : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string Currency { get; set; } = "USD";
    public JournalStatus Status { get; set; } = JournalStatus.Draft;
    public string Source { get; set; } = "Manual";
    public Guid? SourceId { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }

    public ICollection<JournalLine> Lines { get; set; } = [];

    public static JournalEntry Create(
        string number,
        DateOnly date,
        string description,
        string? reference,
        string currency,
        string source,
        Guid? sourceId,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("journal.number.required", "A journal number is required.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("journal.description.required", "A journal description is required.");

        return new JournalEntry
        {
            Number = number.Trim().ToUpperInvariant(),
            Date = date,
            Description = description.Trim(),
            Reference = GlAccount.Clean(reference),
            Currency = NormaliseCurrency(currency),
            Status = JournalStatus.Draft,
            Source = string.IsNullOrWhiteSpace(source) ? "Manual" : source.Trim(),
            SourceId = sourceId
        };
    }

    public void ReplaceLines(IEnumerable<JournalLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.JournalEntryId = Id;
            Lines.Add(line);
        }

        Recalculate();
    }

    public void Recalculate()
    {
        if (Lines.Count < 2)
            throw new DomainException("journal.lines.minimum", "A journal needs at least two lines.");
        if (Lines.Any(l => l.Debit < 0 || l.Credit < 0))
            throw new DomainException("journal.line.negative", "Journal amounts cannot be negative.");
        if (Lines.Any(l => l.Debit > 0 && l.Credit > 0))
            throw new DomainException("journal.line.both", "A journal line cannot be both a debit and a credit.");
        if (Lines.Any(l => l.Debit == 0 && l.Credit == 0))
            throw new DomainException("journal.line.empty", "A journal line needs a debit or a credit.");

        TotalDebit = Round(Lines.Sum(l => l.Debit));
        TotalCredit = Round(Lines.Sum(l => l.Credit));
    }

    public bool IsBalanced => Round(TotalDebit - TotalCredit) == 0m;

    public void Post(DateTimeOffset now, Guid? postedBy)
    {
        if (Status == JournalStatus.Posted)
            throw new DomainException("journal.already_posted", "This journal has already been posted.");

        Recalculate();

        if (TotalDebit <= 0)
            throw new DomainException("journal.total.invalid", "A journal must post a non-zero amount.");
        if (!IsBalanced)
            throw new DomainException("journal.unbalanced",
                $"The journal is unbalanced by {Math.Abs(TotalDebit - TotalCredit):N2}; debits must equal credits.");

        Status = JournalStatus.Posted;
        PostedAt = now;
        PostedBy = postedBy;
    }

    internal static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string NormaliseCurrency(string? currency) =>
        string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();
}

public sealed class JournalLine : Entity
{
    public Guid JournalEntryId { get; set; }
    public Guid AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }

    public JournalEntry? JournalEntry { get; set; }

    public static JournalLine Create(
        Guid accountId,
        string accountCode,
        string accountName,
        string? description,
        decimal debit,
        decimal credit)
    {
        if (accountId == Guid.Empty)
            throw new DomainException("journal.line.account", "Each journal line needs an account.");
        if (string.IsNullOrWhiteSpace(accountCode))
            throw new DomainException("journal.line.account", "Each journal line needs an account.");
        if (debit < 0 || credit < 0)
            throw new DomainException("journal.line.negative", "Journal amounts cannot be negative.");
        if (debit > 0 && credit > 0)
            throw new DomainException("journal.line.both", "A journal line cannot be both a debit and a credit.");
        if (debit == 0 && credit == 0)
            throw new DomainException("journal.line.empty", "A journal line needs a debit or a credit.");

        return new JournalLine
        {
            AccountId = accountId,
            AccountCode = accountCode.Trim().ToUpperInvariant(),
            AccountName = accountName.Trim(),
            Description = GlAccount.Clean(description),
            Debit = JournalEntry.Round(debit),
            Credit = JournalEntry.Round(credit)
        };
    }
}

/// <summary>Customer receivable raised from sales. Posting creates the AR journal.</summary>
public sealed class SalesInvoice : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly DueDate { get; set; }
    public string Currency { get; set; } = "USD";
    public InvoiceLifecycle Status { get; set; } = InvoiceLifecycle.Draft;
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public string? Notes { get; set; }
    public Guid? JournalEntryId { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string? VoidReason { get; set; }

    public ICollection<InvoiceLine> Lines { get; set; } = [];
    public ICollection<Receipt> Receipts { get; set; } = [];

    public decimal Balance => JournalEntry.Round(Total - AmountPaid);

    public bool IsOpen => Status == InvoiceLifecycle.Issued && Balance > 0;

    public static SalesInvoice Create(
        string number,
        Guid customerId,
        DateOnly date,
        int dueDays,
        string currency,
        string? notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("invoice.number.required", "An invoice number is required.");
        if (customerId == Guid.Empty)
            throw new DomainException("invoice.customer.required", "An invoice needs a customer.");
        if (dueDays is < 0 or > 365)
            throw new DomainException("invoice.due.invalid", "Payment terms must be between 0 and 365 days.");

        return new SalesInvoice
        {
            Number = number.Trim().ToUpperInvariant(),
            CustomerId = customerId,
            Date = date,
            DueDate = date.AddDays(dueDays),
            Currency = JournalEntry.NormaliseCurrency(currency),
            Status = InvoiceLifecycle.Draft,
            Notes = GlAccount.Clean(notes)
        };
    }

    public void ReplaceLines(IEnumerable<InvoiceLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            line.InvoiceId = Id;
            Lines.Add(line);
        }

        SubTotal = JournalEntry.Round(Lines.Sum(l => l.LineTotal - l.TaxAmount));
        TaxTotal = JournalEntry.Round(Lines.Sum(l => l.TaxAmount));
        Total = JournalEntry.Round(SubTotal + TaxTotal);

        if (Lines.Count == 0)
            throw new DomainException("invoice.lines.required", "Add at least one invoice line.");
        if (Total <= 0)
            throw new DomainException("invoice.total.invalid", "The invoice total must be greater than zero.");
    }

    public void Issue(DateTimeOffset now)
    {
        if (Status != InvoiceLifecycle.Draft)
            throw new DomainException("invoice.not_draft", "Only a draft invoice can be issued.");
        if (Lines.Count == 0)
            throw new DomainException("invoice.lines.required", "Add at least one invoice line before issuing.");

        Status = InvoiceLifecycle.Issued;
        IssuedAt = now;
    }

    public void RecordPayment(decimal amount)
    {
        if (Status != InvoiceLifecycle.Issued)
            throw new DomainException("invoice.not_issued", "Only an issued invoice can take a payment.");
        if (amount <= 0)
            throw new DomainException("invoice.payment.invalid", "A receipt must be greater than zero.");
        if (amount > Balance)
            throw new DomainException("invoice.payment.exceeds",
                $"The receipt exceeds the outstanding balance of {Balance:N2}.");

        AmountPaid = JournalEntry.Round(AmountPaid + amount);
    }

    public void Void(string reason, DateTimeOffset now)
    {
        if (Status == InvoiceLifecycle.Void)
            throw new DomainException("invoice.already_void", "This invoice is already void.");
        if (AmountPaid > 0)
            throw new DomainException("invoice.paid", "An invoice with receipts cannot be voided.");

        Status = InvoiceLifecycle.Void;
        VoidedAt = now;
        VoidReason = GlAccount.Clean(reason) ?? "Voided.";
    }
}

public sealed class InvoiceLine : Entity
{
    public Guid InvoiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    public SalesInvoice? Invoice { get; set; }

    public static InvoiceLine Create(string description, decimal quantity, decimal unitPrice, decimal taxAmount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("invoice.line.description", "An invoice line needs a description.");
        if (quantity <= 0)
            throw new DomainException("invoice.line.quantity", "An invoice line quantity must be greater than zero.");
        if (unitPrice < 0)
            throw new DomainException("invoice.line.price", "An invoice line price cannot be negative.");
        if (taxAmount < 0)
            throw new DomainException("invoice.line.tax", "Tax cannot be negative.");

        var gross = JournalEntry.Round(quantity * unitPrice);
        return new InvoiceLine
        {
            Description = description.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            TaxAmount = JournalEntry.Round(taxAmount),
            LineTotal = JournalEntry.Round(gross + taxAmount)
        };
    }
}

/// <summary>Cash collected against a receivable. Each receipt posts a bank/cash journal.</summary>
public sealed class Receipt : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public Guid InvoiceId { get; set; }
    public Guid CustomerId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.BankTransfer;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public Guid? JournalEntryId { get; set; }

    public SalesInvoice? Invoice { get; set; }

    public static Receipt Create(
        string number,
        Guid invoiceId,
        Guid customerId,
        DateOnly date,
        decimal amount,
        PaymentMethod method,
        string? reference,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("receipt.number.required", "A receipt number is required.");
        if (invoiceId == Guid.Empty)
            throw new DomainException("receipt.invoice.required", "A receipt needs an invoice.");
        if (amount <= 0)
            throw new DomainException("receipt.amount.invalid", "A receipt must be greater than zero.");

        return new Receipt
        {
            Number = number.Trim().ToUpperInvariant(),
            InvoiceId = invoiceId,
            CustomerId = customerId,
            Date = date,
            Amount = JournalEntry.Round(amount),
            Method = method,
            Reference = GlAccount.Clean(reference),
            Notes = GlAccount.Clean(notes)
        };
    }
}
