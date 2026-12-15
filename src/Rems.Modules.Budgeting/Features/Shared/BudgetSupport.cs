using Dapper;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Budgeting.Domain;

namespace Rems.Modules.Budgeting.Features.Shared;

internal static class BudgetNumbers
{
    public static async Task<string> NextBudgetAsync(
        IApplicationDbContext db,
        int fiscalYear,
        CancellationToken cancellationToken)
    {
        var prefix = $"BUD-{fiscalYear}-";
        var last = await db.Set<Budget>()
            .IgnoreQueryFilters()
            .Where(b => b.Number.StartsWith(prefix))
            .OrderByDescending(b => b.Number)
            .Select(b => b.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal sealed record AccountLookup(
    string Code,
    string Name,
    string Type,
    bool IsPostable);

internal sealed record ActualRow(string AccountCode, decimal Debit, decimal Credit);

internal sealed record MonthlyActualRow(int Month, string AccountCode, decimal Debit, decimal Credit);

/// <summary>
/// Cross-module read directory. Budgeting links lines to general-ledger accounts and reads
/// posted journals with Dapper, so the module never references the Accounting assembly.
/// </summary>
internal sealed class BudgetDirectory(ISqlConnectionFactory connections)
{
    public async Task<IReadOnlyList<AccountLookup>> ListAccountsAsync(
        string? search,
        int limit,
        CancellationToken cancellationToken)
    {
        using var connection = connections.Create();
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var rows = await connection.QueryAsync<AccountLookup>(new CommandDefinition(
            """
            SELECT TOP(@Limit) Code, Name, Type, IsPostable
            FROM acc.Accounts
            WHERE IsDeleted = 0 AND IsPostable = 1
              AND (@Term IS NULL OR Code LIKE @Pattern OR Name LIKE @Pattern)
            ORDER BY Code
            """,
            new { Limit = Math.Clamp(limit, 1, 500), Term = term, Pattern = term is null ? null : $"%{term}%" },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task<IReadOnlyDictionary<string, (decimal Debit, decimal Credit)>> ActualsByAccountAsync(
        int fiscalYear,
        IReadOnlyCollection<string> accountCodes,
        CancellationToken cancellationToken)
    {
        if (accountCodes.Count == 0)
            return new Dictionary<string, (decimal, decimal)>(StringComparer.OrdinalIgnoreCase);

        using var connection = connections.Create();
        var rows = await connection.QueryAsync<ActualRow>(new CommandDefinition(
            """
            SELECT l.AccountCode, SUM(l.Debit) AS Debit, SUM(l.Credit) AS Credit
            FROM acc.JournalLines l
            INNER JOIN acc.Journals j ON j.Id = l.JournalEntryId
            WHERE j.IsDeleted = 0 AND l.IsDeleted = 0 AND j.Status = 'Posted'
              AND YEAR(j.Date) = @Year
              AND l.AccountCode IN @Codes
            GROUP BY l.AccountCode
            """,
            new { Year = fiscalYear, Codes = accountCodes.ToArray() },
            cancellationToken: cancellationToken));

        return rows.ToDictionary(
            r => r.AccountCode,
            r => (r.Debit, r.Credit),
            StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<MonthlyActualRow>> MonthlyActualsAsync(
        int fiscalYear,
        IReadOnlyCollection<string> accountCodes,
        CancellationToken cancellationToken)
    {
        if (accountCodes.Count == 0)
            return [];

        using var connection = connections.Create();
        var rows = await connection.QueryAsync<MonthlyActualRow>(new CommandDefinition(
            """
            SELECT MONTH(j.Date) AS [Month], l.AccountCode,
                   SUM(l.Debit) AS Debit, SUM(l.Credit) AS Credit
            FROM acc.JournalLines l
            INNER JOIN acc.Journals j ON j.Id = l.JournalEntryId
            WHERE j.IsDeleted = 0 AND l.IsDeleted = 0 AND j.Status = 'Posted'
              AND YEAR(j.Date) = @Year
              AND l.AccountCode IN @Codes
            GROUP BY MONTH(j.Date), l.AccountCode
            """,
            new { Year = fiscalYear, Codes = accountCodes.ToArray() },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }
}

internal static class BudgetMath
{
    public static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal Actual(
        BudgetLineType lineType,
        decimal debit,
        decimal credit) => Round(lineType == BudgetLineType.Revenue ? credit - debit : debit - credit);

    public static bool IsFavourable(BudgetLineType lineType, decimal variance) =>
        lineType == BudgetLineType.Revenue ? variance >= 0 : variance <= 0;
}
