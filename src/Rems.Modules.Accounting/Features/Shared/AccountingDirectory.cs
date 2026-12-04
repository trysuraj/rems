using Dapper;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Accounting.Features.Shared;

internal sealed record CustomerRef(Guid Id, string Number, string DisplayName, string? Email);

/// <summary>
/// Cross-module read directory. Accounting stores customer ids and reads display fields
/// with Dapper so the module assembly never references the Customers module.
/// </summary>
internal sealed class AccountingDirectory(ISqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<CustomerRef>> SearchCustomersAsync(
        string? search,
        int limit,
        CancellationToken cancellationToken)
    {
        using var connection = connections.Create();
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var rows = await connection.QueryAsync<CustomerRef>(new CommandDefinition(
            """
            SELECT TOP(@Limit) Id, Number,
                   COALESCE(NULLIF(CompanyName, ''),
                            LTRIM(RTRIM(COALESCE(FirstName, '') + ' ' + COALESCE(LastName, '')))) AS DisplayName,
                   Email
            FROM crx.Customers
            WHERE IsDeleted = 0
              AND (@Term IS NULL OR Number LIKE @Pattern OR CompanyName LIKE @Pattern
                   OR FirstName LIKE @Pattern OR LastName LIKE @Pattern OR Email LIKE @Pattern)
            ORDER BY DisplayName
            """,
            new { Limit = limit, Term = term, Pattern = term is null ? null : $"%{term}%" },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task<IReadOnlyDictionary<Guid, CustomerRef>> ResolveAsync(
        IEnumerable<Guid> customerIds,
        CancellationToken cancellationToken)
    {
        var ids = customerIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, CustomerRef>();

        using var connection = connections.Create();
        var rows = await connection.QueryAsync<CustomerRef>(new CommandDefinition(
            """
            SELECT Id, Number,
                   COALESCE(NULLIF(CompanyName, ''),
                            LTRIM(RTRIM(COALESCE(FirstName, '') + ' ' + COALESCE(LastName, '')))) AS DisplayName,
                   Email
            FROM crx.Customers
            WHERE Id IN @Ids
            """,
            new { Ids = ids },
            cancellationToken: cancellationToken));

        return rows.ToDictionary(x => x.Id);
    }
}

internal sealed class CustomerLookup(IReadOnlyDictionary<Guid, CustomerRef> customers)
{
    public CustomerRef? Get(Guid? id) =>
        id is { } key && customers.TryGetValue(key, out var value) ? value : null;

    public string Name(Guid? id) => Get(id)?.DisplayName ?? "—";

    public string Number(Guid? id) => Get(id)?.Number ?? "—";
}

/// <summary>Standard ledger accounts used by automated sales postings.</summary>
internal static class StandardAccounts
{
    public const string Cash = "1000";
    public const string Bank = "1010";
    public const string Receivable = "1100";
    public const string VatPayable = "2100";
    public const string Revenue = "4000";

    public static async Task<GlAccount> GetAsync(
        IApplicationDbContext db,
        string code,
        CancellationToken cancellationToken)
    {
        var account = await db.Set<GlAccount>()
            .FirstOrDefaultAsync(a => a.Code == code, cancellationToken)
            ?? throw new ConflictException(
                $"The ledger account {code} is missing. Seed or create the standard chart of accounts first.");

        if (!account.IsActive || !account.IsPostable)
            throw new ConflictException($"The ledger account {code} is not postable.");

        return account;
    }
}

internal static class AccountingNumbers
{
    public static async Task<string> NextJournalAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"JE-{date.Year}-";
        var last = await db.Set<JournalEntry>()
            .IgnoreQueryFilters()
            .Where(j => j.Number.StartsWith(prefix))
            .OrderByDescending(j => j.Number)
            .Select(j => j.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextInvoiceAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"INV-{date.Year}-";
        var last = await db.Set<SalesInvoice>()
            .IgnoreQueryFilters()
            .Where(i => i.Number.StartsWith(prefix))
            .OrderByDescending(i => i.Number)
            .Select(i => i.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextReceiptAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"RCT-{date.Year}-";
        var last = await db.Set<Receipt>()
            .IgnoreQueryFilters()
            .Where(r => r.Number.StartsWith(prefix))
            .OrderByDescending(r => r.Number)
            .Select(r => r.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal static class InvoiceStatus
{
    public static string For(SalesInvoice invoice, DateOnly today)
    {
        if (invoice.Status == InvoiceLifecycle.Void) return "Void";
        if (invoice.Status == InvoiceLifecycle.Draft) return "Draft";
        if (invoice.Balance <= 0) return "Paid";
        if (invoice.DueDate < today) return "Overdue";
        if (invoice.AmountPaid > 0) return "PartPaid";
        return "Issued";
    }
}
