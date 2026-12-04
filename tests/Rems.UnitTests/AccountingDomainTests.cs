using Rems.Modules.Accounting.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class JournalEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static JournalEntry NewJournal(params JournalLine[] lines)
    {
        var journal = JournalEntry.Create(
            "je-2026-0001", Today, "Test journal", null, "usd", "Manual", null, Now);
        journal.ReplaceLines(lines);
        return journal;
    }

    private static JournalLine Line(decimal debit, decimal credit) =>
        JournalLine.Create(Guid.NewGuid(), "1000", "Cash", null, debit, credit);

    [Fact]
    public void Balanced_journal_posts_once_and_totals_both_sides()
    {
        var journal = NewJournal(Line(250m, 0m), Line(0m, 250m));

        Assert.Equal(250m, journal.TotalDebit);
        Assert.Equal(250m, journal.TotalCredit);
        Assert.True(journal.IsBalanced);
        Assert.Equal(JournalStatus.Draft, journal.Status);

        journal.Post(Now, Guid.NewGuid());

        Assert.Equal(JournalStatus.Posted, journal.Status);
        Assert.Equal(Now, journal.PostedAt);
        Assert.Equal("journal.already_posted", Assert.Throws<DomainException>(() => journal.Post(Now, null)).Code);
    }

    [Fact]
    public void Unbalanced_journal_is_rejected_at_posting()
    {
        var journal = NewJournal(Line(100m, 0m), Line(0m, 90m));

        Assert.False(journal.IsBalanced);
        Assert.Equal("journal.unbalanced", Assert.Throws<DomainException>(() => journal.Post(Now, null)).Code);
    }

    [Fact]
    public void Journal_needs_at_least_two_lines()
    {
        var journal = JournalEntry.Create(
            "JE-2026-0002", Today, "Single line", null, "USD", "Manual", null, Now);

        var error = Assert.Throws<DomainException>(() => journal.ReplaceLines([Line(10m, 0m)]));
        Assert.Equal("journal.lines.minimum", error.Code);
    }

    [Fact]
    public void Journal_line_cannot_be_both_debit_and_credit()
    {
        var error = Assert.Throws<DomainException>(() => Line(10m, 10m));
        Assert.Equal("journal.line.both", error.Code);

        var empty = Assert.Throws<DomainException>(() => Line(0m, 0m));
        Assert.Equal("journal.line.empty", empty.Code);
    }

    [Fact]
    public void Create_normalises_number_and_currency()
    {
        var journal = JournalEntry.Create(
            " je-2026-0003 ", Today, "Opening entry", " opn-1 ", "usd", "Manual", null, Now);

        Assert.Equal("JE-2026-0003", journal.Number);
        Assert.Equal("USD", journal.Currency);
        Assert.Equal("opn-1", journal.Reference);
        Assert.Equal("Manual", journal.Source);
    }
}

public class SalesInvoiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static SalesInvoice NewInvoice(decimal price = 1_000m, decimal tax = 180m)
    {
        var invoice = SalesInvoice.Create(
            "inv-2026-0001", Guid.NewGuid(), Today, 30, "usd", null, Now);
        invoice.ReplaceLines([InvoiceLine.Create("Plot A-01", 1m, price, tax)]);
        return invoice;
    }

    [Fact]
    public void Invoice_totals_include_tax_and_balance_tracks_payments()
    {
        var invoice = NewInvoice();

        Assert.Equal(1_000m, invoice.SubTotal);
        Assert.Equal(180m, invoice.TaxTotal);
        Assert.Equal(1_180m, invoice.Total);
        Assert.Equal(1_180m, invoice.Balance);

        invoice.Issue(Now);
        invoice.RecordPayment(500m);

        Assert.Equal(InvoiceLifecycle.Issued, invoice.Status);
        Assert.Equal(500m, invoice.AmountPaid);
        Assert.Equal(680m, invoice.Balance);

        invoice.RecordPayment(680m);

        Assert.Equal(0m, invoice.Balance);
        Assert.False(invoice.IsOpen);
    }

    [Fact]
    public void Receipt_cannot_exceed_the_outstanding_balance()
    {
        var invoice = NewInvoice();
        invoice.Issue(Now);

        var error = Assert.Throws<DomainException>(() => invoice.RecordPayment(1_500m));
        Assert.Equal("invoice.payment.exceeds", error.Code);
    }

    [Fact]
    public void Only_an_issued_invoice_can_take_a_payment()
    {
        var invoice = NewInvoice();

        var error = Assert.Throws<DomainException>(() => invoice.RecordPayment(100m));
        Assert.Equal("invoice.not_issued", error.Code);
    }

    [Fact]
    public void Voiding_is_blocked_once_money_has_been_collected()
    {
        var invoice = NewInvoice();
        invoice.Issue(Now);
        invoice.RecordPayment(100m);

        Assert.Equal("invoice.paid", Assert.Throws<DomainException>(() => invoice.Void("Duplicate", Now)).Code);
    }

    [Fact]
    public void Voiding_an_unpaid_invoice_records_the_reason()
    {
        var invoice = NewInvoice();
        invoice.Issue(Now);

        invoice.Void("Raised in error", Now.AddDays(1));

        Assert.Equal(InvoiceLifecycle.Void, invoice.Status);
        Assert.Equal("Raised in error", invoice.VoidReason);
        Assert.NotNull(invoice.VoidedAt);
    }

    [Fact]
    public void Invoice_terms_are_validated()
    {
        var error = Assert.Throws<DomainException>(() => SalesInvoice.Create(
            "INV-2026-0002", Guid.NewGuid(), Today, 400, "USD", null, Now));
        Assert.Equal("invoice.due.invalid", error.Code);
    }

    [Fact]
    public void Receipt_and_line_inputs_are_normalised()
    {
        var invoice = NewInvoice();
        invoice.Issue(Now);

        var receipt = Receipt.Create(
            " rct-2026-0001 ", invoice.Id, invoice.CustomerId, Today, 250m,
            PaymentMethod.Cash, " REF-9 ", "Counter collection");

        Assert.Equal("RCT-2026-0001", receipt.Number);
        Assert.Equal(250m, receipt.Amount);
        Assert.Equal(PaymentMethod.Cash, receipt.Method);
        Assert.Equal("REF-9", receipt.Reference);

        var line = InvoiceLine.Create("  Plot A-02  ", 2m, 100m, 36m);
        Assert.Equal("Plot A-02", line.Description);
        Assert.Equal(236m, line.LineTotal);
    }
}

public class GlAccountTests
{
    [Fact]
    public void Codes_are_uppercased_and_debit_normal_accounts_are_assets_or_expenses()
    {
        var asset = GlAccount.Create(" 1000 ", "Cash", AccountType.Asset, null, null, true);
        var revenue = GlAccount.Create("4000", "Revenue", AccountType.Revenue, null, null, true);

        Assert.Equal("1000", asset.Code);
        Assert.True(asset.IsDebitNormal);
        Assert.False(revenue.IsDebitNormal);
    }

    [Fact]
    public void Account_requires_a_code_and_a_name()
    {
        Assert.Equal("account.code.required", Assert.Throws<DomainException>(
            () => GlAccount.Create(" ", "Cash", AccountType.Asset, null, null, true)).Code);
        Assert.Equal("account.name.required", Assert.Throws<DomainException>(
            () => GlAccount.Create("1000", " ", AccountType.Asset, null, null, true)).Code);
    }
}
