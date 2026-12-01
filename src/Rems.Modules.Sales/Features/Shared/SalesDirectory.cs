using Dapper;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;

namespace Rems.Modules.Sales.Features.Shared;

internal sealed record CustomerRef(Guid Id, string Number, string DisplayName, string? Email);

internal sealed record PlotRef(
    Guid Id,
    Guid DevelopmentId,
    string PlotNumber,
    decimal Price,
    string Currency,
    string Status,
    string DevelopmentName);

internal sealed record DevelopmentRef(Guid Id, string Code, string Name);

internal sealed record UserRef(Guid Id, string DisplayName);

internal sealed record UserOption(Guid Id, string DisplayName, string Email, string? JobTitle);

/// <summary>
/// Cross-module read directory. Sales links to customers, plots and developments by id and
/// reads their display fields with Dapper, so the module assembly never references another
/// module. Writes that belong to Properties go through <see cref="ISalesInventoryCoordinator"/>.
/// </summary>
internal sealed class SalesDirectory(ISqlConnectionFactory connections)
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

    public async Task<IReadOnlyList<DevelopmentRef>> ListDevelopmentsAsync(
        int limit,
        CancellationToken cancellationToken)
    {
        using var connection = connections.Create();
        var rows = await connection.QueryAsync<DevelopmentRef>(new CommandDefinition(
            "SELECT TOP(@Limit) Id, Code, Name FROM prop.Developments WHERE IsDeleted = 0 ORDER BY Name",
            new { Limit = limit },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task<IReadOnlyList<UserOption>> ListUsersAsync(
        int limit,
        CancellationToken cancellationToken)
    {
        using var connection = connections.Create();
        var rows = await connection.QueryAsync<UserOption>(new CommandDefinition(
            """
            SELECT TOP(@Limit) Id, DisplayName, Email, JobTitle
            FROM core.Users
            WHERE IsDeleted = 0 AND IsActive = 1
            ORDER BY DisplayName
            """,
            new { Limit = limit },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task<IReadOnlyList<PlotRef>> ListPlotsAsync(
        Guid? developmentId,
        int limit,
        CancellationToken cancellationToken)
    {
        using var connection = connections.Create();
        var rows = await connection.QueryAsync<PlotRef>(new CommandDefinition(
            """
            SELECT TOP(@Limit) p.Id, p.DevelopmentId, p.PlotNumber, p.Price, p.Currency, p.Status,
                   d.Name AS DevelopmentName
            FROM prop.Plots p
            INNER JOIN prop.Developments d ON d.Id = p.DevelopmentId
            WHERE p.IsDeleted = 0 AND (@DevelopmentId IS NULL OR p.DevelopmentId = @DevelopmentId)
            ORDER BY p.PlotNumber
            """,
            new { Limit = limit, DevelopmentId = developmentId },
            cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task<SalesLookup> ResolveAsync(
        IEnumerable<Guid> customerIds,
        IEnumerable<Guid> developmentIds,
        IEnumerable<Guid> plotIds,
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var customers = customerIds.Distinct().ToArray();
        var developments = developmentIds.Distinct().ToArray();
        var plots = plotIds.Distinct().ToArray();
        var users = userIds.Distinct().ToArray();

        using var connection = connections.Create();

        CustomerRef[] customerRows = customers.Length == 0
            ? []
            : (await connection.QueryAsync<CustomerRef>(new CommandDefinition(
                """
                SELECT Id, Number,
                       COALESCE(NULLIF(CompanyName, ''),
                                LTRIM(RTRIM(COALESCE(FirstName, '') + ' ' + COALESCE(LastName, '')))) AS DisplayName,
                       Email
                FROM crx.Customers
                WHERE Id IN @Ids
                """,
                new { Ids = customers },
                cancellationToken: cancellationToken))).ToArray();

        DevelopmentRef[] developmentRows = developments.Length == 0
            ? []
            : (await connection.QueryAsync<DevelopmentRef>(new CommandDefinition(
                "SELECT Id, Code, Name FROM prop.Developments WHERE Id IN @Ids",
                new { Ids = developments },
                cancellationToken: cancellationToken))).ToArray();

        PlotRef[] plotRows = plots.Length == 0
            ? []
            : (await connection.QueryAsync<PlotRef>(new CommandDefinition(
                """
                SELECT p.Id, p.DevelopmentId, p.PlotNumber, p.Price, p.Currency, p.Status,
                       d.Name AS DevelopmentName
                FROM prop.Plots p
                INNER JOIN prop.Developments d ON d.Id = p.DevelopmentId
                WHERE p.Id IN @Ids
                """,
                new { Ids = plots },
                cancellationToken: cancellationToken))).ToArray();

        UserRef[] userRows = users.Length == 0
            ? []
            : (await connection.QueryAsync<UserRef>(new CommandDefinition(
                "SELECT Id, DisplayName FROM core.Users WHERE Id IN @Ids",
                new { Ids = users },
                cancellationToken: cancellationToken))).ToArray();

        return new SalesLookup(
            customerRows.ToDictionary(x => x.Id),
            developmentRows.ToDictionary(x => x.Id),
            plotRows.ToDictionary(x => x.Id),
            userRows.ToDictionary(x => x.Id));
    }
}

internal sealed class SalesLookup(
    IReadOnlyDictionary<Guid, CustomerRef> customers,
    IReadOnlyDictionary<Guid, DevelopmentRef> developments,
    IReadOnlyDictionary<Guid, PlotRef> plots,
    IReadOnlyDictionary<Guid, UserRef> users)
{
    public CustomerRef? Customer(Guid? id) =>
        id is { } key && customers.TryGetValue(key, out var value) ? value : null;

    public DevelopmentRef? Development(Guid? id) =>
        id is { } key && developments.TryGetValue(key, out var value) ? value : null;

    public PlotRef? Plot(Guid? id) =>
        id is { } key && plots.TryGetValue(key, out var value) ? value : null;

    public string CustomerName(Guid? id) => Customer(id)?.DisplayName ?? "—";

    public string DevelopmentName(Guid? id) => Development(id)?.Name ?? "—";

    public string? PlotNumber(Guid? id) => Plot(id)?.PlotNumber;

    public string? UserName(Guid? id) =>
        id is { } key && users.TryGetValue(key, out var value) ? value.DisplayName : null;
}

internal static class SalesNumbers
{
    public static async Task<string> NextQuoteAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"QUO-{date.Year}-";
        var last = await db.Set<Quote>()
            .IgnoreQueryFilters()
            .Where(q => q.Number.StartsWith(prefix))
            .OrderByDescending(q => q.Number)
            .Select(q => q.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }

    public static async Task<string> NextContractAsync(
        IApplicationDbContext db,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var prefix = $"CTR-{date.Year}-";
        var last = await db.Set<Contract>()
            .IgnoreQueryFilters()
            .Where(c => c.Number.StartsWith(prefix))
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}
