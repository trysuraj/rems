using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.Modules.Accounting.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Accounting.Features.Invoices;

public sealed record InvoiceLineDto(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record InvoiceListItemDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    string CustomerNumber,
    DateOnly Date,
    DateOnly DueDate,
    string Currency,
    decimal Total,
    decimal AmountPaid,
    decimal Balance,
    string Status,
    DateTimeOffset? IssuedAt);

public sealed record ReceiptDto(
    Guid Id,
    string Number,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid CustomerId,
    string CustomerName,
    DateOnly Date,
    decimal Amount,
    string Method,
    string? Reference,
    string? Notes,
    DateTimeOffset? CreatedAt);

public sealed record InvoiceDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    string CustomerNumber,
    DateOnly Date,
    DateOnly DueDate,
    string Currency,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Total,
    decimal AmountPaid,
    decimal Balance,
    string? Notes,
    Guid? JournalEntryId,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    IReadOnlyList<InvoiceLineDto> Lines,
    IReadOnlyList<ReceiptDto> Receipts,
    DateTimeOffset? CreatedAt);

public sealed record InvoiceLineInput(string Description, decimal Quantity, decimal UnitPrice, decimal TaxAmount);

internal static class InvoiceMappings
{
    public static InvoiceLineDto ToDto(InvoiceLine line) => new(
        line.Id,
        line.Description,
        line.Quantity,
        line.UnitPrice,
        line.TaxAmount,
        line.LineTotal);

    public static InvoiceListItemDto ToListItem(SalesInvoice invoice, CustomerLookup lookup, DateOnly today) => new(
        invoice.Id,
        invoice.Number,
        invoice.CustomerId,
        lookup.Name(invoice.CustomerId),
        lookup.Number(invoice.CustomerId),
        invoice.Date,
        invoice.DueDate,
        invoice.Currency,
        invoice.Total,
        invoice.AmountPaid,
        invoice.Balance,
        InvoiceStatus.For(invoice, today),
        invoice.IssuedAt);

    public static ReceiptDto ToDto(Receipt receipt, string invoiceNumber, CustomerLookup lookup) => new(
        receipt.Id,
        receipt.Number,
        receipt.InvoiceId,
        invoiceNumber,
        receipt.CustomerId,
        lookup.Name(receipt.CustomerId),
        receipt.Date,
        receipt.Amount,
        receipt.Method.ToString(),
        receipt.Reference,
        receipt.Notes,
        receipt.CreatedAt);

    public static InvoiceDto ToDto(SalesInvoice invoice, CustomerLookup lookup, DateOnly today) => new(
        invoice.Id,
        invoice.Number,
        invoice.CustomerId,
        lookup.Name(invoice.CustomerId),
        lookup.Number(invoice.CustomerId),
        invoice.Date,
        invoice.DueDate,
        invoice.Currency,
        InvoiceStatus.For(invoice, today),
        invoice.SubTotal,
        invoice.TaxTotal,
        invoice.Total,
        invoice.AmountPaid,
        invoice.Balance,
        invoice.Notes,
        invoice.JournalEntryId,
        invoice.IssuedAt,
        invoice.VoidedAt,
        invoice.VoidReason,
        invoice.Lines.OrderBy(l => l.CreatedAt).Select(ToDto).ToArray(),
        invoice.Receipts.OrderBy(r => r.Date).Select(r => ToDto(r, invoice.Number, lookup)).ToArray(),
        invoice.CreatedAt);
}

public sealed record ListInvoicesQuery(
    string? Status,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<InvoiceListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.invoices.read";
}

internal sealed class ListInvoicesHandler(IApplicationDbContext db, AccountingDirectory directory, IClock clock)
    : IQueryHandler<ListInvoicesQuery, PagedResult<InvoiceListItemDto>>
{
    public async Task<PagedResult<InvoiceListItemDto>> Handle(
        ListInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var query = db.Set<SalesInvoice>().AsNoTracking();

        Guid[] customerMatches = [];
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            customerMatches = (await directory.SearchCustomersAsync(term, 50, cancellationToken))
                .Select(c => c.Id)
                .ToArray();
            query = query.Where(i => i.Number.Contains(term) || customerMatches.Contains(i.CustomerId));
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            query = request.Status.Trim().ToLowerInvariant() switch
            {
                "draft" => query.Where(i => i.Status == InvoiceLifecycle.Draft),
                "void" => query.Where(i => i.Status == InvoiceLifecycle.Void),
                "paid" => query.Where(i => i.Status == InvoiceLifecycle.Issued && i.AmountPaid >= i.Total),
                "overdue" => query.Where(i =>
                    i.Status == InvoiceLifecycle.Issued && i.AmountPaid < i.Total && i.DueDate < today),
                "partpaid" => query.Where(i =>
                    i.Status == InvoiceLifecycle.Issued && i.AmountPaid > 0
                    && i.AmountPaid < i.Total && i.DueDate >= today),
                "issued" => query.Where(i =>
                    i.Status == InvoiceLifecycle.Issued && i.AmountPaid == 0 && i.DueDate >= today),
                _ => query
            };
        }

        var total = await query.CountAsync(cancellationToken);
        var invoices = await query
            .OrderByDescending(i => i.Date)
            .ThenByDescending(i => i.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            invoices.Select(i => i.CustomerId), cancellationToken));

        return new PagedResult<InvoiceListItemDto>(
            invoices.Select(i => InvoiceMappings.ToListItem(i, lookup, today)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetInvoiceQuery(Guid Id) : IQuery<InvoiceDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.invoices.read";
}

internal sealed class GetInvoiceHandler(IApplicationDbContext db, AccountingDirectory directory, IClock clock)
    : IQueryHandler<GetInvoiceQuery, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(GetInvoiceQuery request, CancellationToken cancellationToken)
    {
        var invoice = await db.Set<SalesInvoice>().AsNoTracking()
            .Include(i => i.Lines)
            .Include(i => i.Receipts)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Invoice", request.Id);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            [invoice.CustomerId], cancellationToken));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        return InvoiceMappings.ToDto(invoice, lookup, today);
    }
}

public sealed record ListReceiptsQuery(
    string? Search,
    PageRequest Page) : IQuery<PagedResult<ReceiptDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.receipts.read";
}

internal sealed class ListReceiptsHandler(IApplicationDbContext db, AccountingDirectory directory)
    : IQueryHandler<ListReceiptsQuery, PagedResult<ReceiptDto>>
{
    public async Task<PagedResult<ReceiptDto>> Handle(
        ListReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Receipt>().AsNoTracking().Include(r => r.Invoice).AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(r => r.Number.Contains(term)
                || (r.Reference != null && r.Reference.Contains(term))
                || (r.Invoice != null && r.Invoice.Number.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var receipts = await query
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            receipts.Select(r => r.CustomerId), cancellationToken));

        return new PagedResult<ReceiptDto>(
            receipts.Select(r => InvoiceMappings.ToDto(r, r.Invoice?.Number ?? "—", lookup)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record CreateInvoiceCommand(
    Guid CustomerId,
    DateOnly Date,
    int DueDays,
    string Currency,
    string? Notes,
    IReadOnlyList<InvoiceLineInput> Lines) : ICommand<InvoiceDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.invoices.create";
}

internal sealed class CreateInvoiceValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.DueDays).InclusiveBetween(0, 365);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.Lines).NotNull().NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreateInvoiceHandler(
    IApplicationDbContext db,
    AccountingDirectory directory,
    IClock clock) : ICommandHandler<CreateInvoiceCommand, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        var lookup = new CustomerLookup(await directory.ResolveAsync(
            [request.CustomerId], cancellationToken));
        if (lookup.Get(request.CustomerId) is null)
            throw new NotFoundException("Customer", request.CustomerId);

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var number = await AccountingNumbers.NextInvoiceAsync(db, date, cancellationToken);

        var invoice = SalesInvoice.Create(
            number,
            request.CustomerId,
            date,
            request.DueDays,
            request.Currency,
            request.Notes,
            now);

        invoice.ReplaceLines(request.Lines.Select(line => InvoiceLine.Create(
            line.Description,
            line.Quantity,
            line.UnitPrice,
            line.TaxAmount)));

        db.Set<SalesInvoice>().Add(invoice);
        await db.SaveChangesAsync(cancellationToken);

        return InvoiceMappings.ToDto(invoice, lookup, DateOnly.FromDateTime(now.UtcDateTime));
    }
}

public sealed record IssueInvoiceCommand(Guid Id) : ICommand<InvoiceDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.invoices.issue";
}

internal sealed class IssueInvoiceHandler(
    IApplicationDbContext db,
    AccountingDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<IssueInvoiceCommand, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(IssueInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await db.Set<SalesInvoice>()
            .Include(i => i.Lines)
            .Include(i => i.Receipts)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Invoice", request.Id);

        var now = clock.UtcNow;
        invoice.Issue(now);

        var receivable = await StandardAccounts.GetAsync(db, StandardAccounts.Receivable, cancellationToken);
        var revenue = await StandardAccounts.GetAsync(db, StandardAccounts.Revenue, cancellationToken);

        var lines = new List<JournalLine>
        {
            JournalLine.Create(receivable.Id, receivable.Code, receivable.Name,
                $"Receivable from invoice {invoice.Number}", invoice.Total, 0),
            JournalLine.Create(revenue.Id, revenue.Code, revenue.Name,
                $"Revenue on invoice {invoice.Number}", 0, invoice.SubTotal)
        };

        if (invoice.TaxTotal > 0)
        {
            var vat = await StandardAccounts.GetAsync(db, StandardAccounts.VatPayable, cancellationToken);
            lines.Add(JournalLine.Create(vat.Id, vat.Code, vat.Name,
                $"Tax on invoice {invoice.Number}", 0, invoice.TaxTotal));
        }

        var journal = JournalEntry.Create(
            await AccountingNumbers.NextJournalAsync(db, invoice.Date, cancellationToken),
            invoice.Date,
            $"Sales invoice {invoice.Number} issued",
            invoice.Number,
            invoice.Currency,
            "SalesInvoice",
            invoice.Id,
            now);
        journal.ReplaceLines(lines);
        journal.Post(now, currentUser.UserId);

        db.Set<JournalEntry>().Add(journal);
        invoice.JournalEntryId = journal.Id;
        await db.SaveChangesAsync(cancellationToken);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            [invoice.CustomerId], cancellationToken));
        return InvoiceMappings.ToDto(invoice, lookup, DateOnly.FromDateTime(now.UtcDateTime));
    }
}

public sealed record VoidInvoiceCommand(Guid Id, string Reason) : ICommand<InvoiceDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.invoices.void";
}

internal sealed class VoidInvoiceHandler(
    IApplicationDbContext db,
    AccountingDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<VoidInvoiceCommand, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(VoidInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await db.Set<SalesInvoice>()
            .Include(i => i.Lines)
            .Include(i => i.Receipts)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Invoice", request.Id);

        var now = clock.UtcNow;
        var wasIssued = invoice.Status == InvoiceLifecycle.Issued;
        invoice.Void(request.Reason, now);

        if (wasIssued)
        {
            var receivable = await StandardAccounts.GetAsync(db, StandardAccounts.Receivable, cancellationToken);
            var revenue = await StandardAccounts.GetAsync(db, StandardAccounts.Revenue, cancellationToken);

            var lines = new List<JournalLine>
            {
                JournalLine.Create(revenue.Id, revenue.Code, revenue.Name,
                    $"Reverse revenue on invoice {invoice.Number}", invoice.SubTotal, 0),
                JournalLine.Create(receivable.Id, receivable.Code, receivable.Name,
                    $"Reverse receivable on invoice {invoice.Number}", 0, invoice.Total)
            };

            if (invoice.TaxTotal > 0)
            {
                var vat = await StandardAccounts.GetAsync(db, StandardAccounts.VatPayable, cancellationToken);
                lines.Insert(1, JournalLine.Create(vat.Id, vat.Code, vat.Name,
                    $"Reverse tax on invoice {invoice.Number}", invoice.TaxTotal, 0));
            }

            var journal = JournalEntry.Create(
                await AccountingNumbers.NextJournalAsync(db, invoice.Date, cancellationToken),
                invoice.Date,
                $"Void sales invoice {invoice.Number}",
                invoice.Number,
                invoice.Currency,
                "SalesInvoiceVoid",
                invoice.Id,
                now);
            journal.ReplaceLines(lines);
            journal.Post(now, currentUser.UserId);
            db.Set<JournalEntry>().Add(journal);
        }

        await db.SaveChangesAsync(cancellationToken);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            [invoice.CustomerId], cancellationToken));
        return InvoiceMappings.ToDto(invoice, lookup, DateOnly.FromDateTime(now.UtcDateTime));
    }
}

public sealed record RecordReceiptCommand(
    Guid InvoiceId,
    DateOnly Date,
    decimal Amount,
    PaymentMethod Method,
    string? Reference,
    string? Notes) : ICommand<ReceiptDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.receipts.create";
}

internal sealed class RecordReceiptValidator : AbstractValidator<RecordReceiptCommand>
{
    public RecordReceiptValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Reference).MaximumLength(120);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class RecordReceiptHandler(
    IApplicationDbContext db,
    AccountingDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<RecordReceiptCommand, ReceiptDto>
{
    public async Task<ReceiptDto> Handle(RecordReceiptCommand request, CancellationToken cancellationToken)
    {
        var invoice = await db.Set<SalesInvoice>()
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundException("Invoice", request.InvoiceId);

        invoice.RecordPayment(request.Amount);

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var cashAccount = request.Method == PaymentMethod.Cash
            ? StandardAccounts.Cash
            : StandardAccounts.Bank;

        var cash = await StandardAccounts.GetAsync(db, cashAccount, cancellationToken);
        var receivable = await StandardAccounts.GetAsync(db, StandardAccounts.Receivable, cancellationToken);

        var journal = JournalEntry.Create(
            await AccountingNumbers.NextJournalAsync(db, date, cancellationToken),
            date,
            $"Receipt against invoice {invoice.Number}",
            invoice.Number,
            invoice.Currency,
            "Receipt",
            invoice.Id,
            now);

        journal.ReplaceLines(
        [
            JournalLine.Create(cash.Id, cash.Code, cash.Name,
                $"Receipt against invoice {invoice.Number}", request.Amount, 0),
            JournalLine.Create(receivable.Id, receivable.Code, receivable.Name,
                $"Receipt against invoice {invoice.Number}", 0, request.Amount)
        ]);
        journal.Post(now, currentUser.UserId);

        var receipt = Receipt.Create(
            await AccountingNumbers.NextReceiptAsync(db, date, cancellationToken),
            invoice.Id,
            invoice.CustomerId,
            date,
            request.Amount,
            request.Method,
            request.Reference,
            request.Notes);
        receipt.JournalEntryId = journal.Id;

        db.Set<JournalEntry>().Add(journal);
        db.Set<Receipt>().Add(receipt);
        await db.SaveChangesAsync(cancellationToken);

        var lookup = new CustomerLookup(await directory.ResolveAsync(
            [invoice.CustomerId], cancellationToken));
        return InvoiceMappings.ToDto(receipt, invoice.Number, lookup);
    }
}
