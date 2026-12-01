using Rems.Modules.Sales.Features.Shared;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales.Features.Lookups;

public sealed record SalesCustomerOptionDto(Guid Id, string Number, string DisplayName, string? Email);

public sealed record SalesDevelopmentOptionDto(Guid Id, string Code, string Name);

public sealed record SalesPlotOptionDto(
    Guid Id,
    Guid DevelopmentId,
    string PlotNumber,
    decimal Price,
    string Currency,
    string Status,
    string DevelopmentName);

public sealed record SalesUserOptionDto(Guid Id, string DisplayName, string Email, string? JobTitle);

/// <summary>
/// Sales-owned lookups so a user with only the Sales module can pick a customer, development
/// or plot without holding a grant on the Customers or Properties modules. Reads go through
/// the cross-module directory; nothing is written here.
/// </summary>
public sealed record SearchSalesCustomersQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<SalesCustomerOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.lookups.read";
}

internal sealed class SearchSalesCustomersHandler(SalesDirectory directory)
    : IQueryHandler<SearchSalesCustomersQuery, IReadOnlyList<SalesCustomerOptionDto>>
{
    public async Task<IReadOnlyList<SalesCustomerOptionDto>> Handle(
        SearchSalesCustomersQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit <= 0 ? 25 : request.Limit, 1, 100);
        var rows = await directory.SearchCustomersAsync(request.Search, limit, cancellationToken);
        return rows.Select(r => new SalesCustomerOptionDto(r.Id, r.Number, r.DisplayName, r.Email)).ToArray();
    }
}

public sealed record ListSalesDevelopmentsQuery(int Limit = 100)
    : IQuery<IReadOnlyList<SalesDevelopmentOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.lookups.read";
}

internal sealed class ListSalesDevelopmentsHandler(SalesDirectory directory)
    : IQueryHandler<ListSalesDevelopmentsQuery, IReadOnlyList<SalesDevelopmentOptionDto>>
{
    public async Task<IReadOnlyList<SalesDevelopmentOptionDto>> Handle(
        ListSalesDevelopmentsQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit <= 0 ? 100 : request.Limit, 1, 200);
        var rows = await directory.ListDevelopmentsAsync(limit, cancellationToken);
        return rows.Select(r => new SalesDevelopmentOptionDto(r.Id, r.Code, r.Name)).ToArray();
    }
}

public sealed record ListSalesPlotsQuery(Guid? DevelopmentId, int Limit = 200)
    : IQuery<IReadOnlyList<SalesPlotOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.lookups.read";
}

internal sealed class ListSalesPlotsHandler(SalesDirectory directory)
    : IQueryHandler<ListSalesPlotsQuery, IReadOnlyList<SalesPlotOptionDto>>
{
    public async Task<IReadOnlyList<SalesPlotOptionDto>> Handle(
        ListSalesPlotsQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit <= 0 ? 200 : request.Limit, 1, 500);
        var rows = await directory.ListPlotsAsync(request.DevelopmentId, limit, cancellationToken);
        return rows
            .Select(r => new SalesPlotOptionDto(
                r.Id, r.DevelopmentId, r.PlotNumber, r.Price, r.Currency, r.Status, r.DevelopmentName))
            .ToArray();
    }
}

public sealed record ListSalesUsersQuery(int Limit = 100)
    : IQuery<IReadOnlyList<SalesUserOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.lookups.read";
}

internal sealed class ListSalesUsersHandler(SalesDirectory directory)
    : IQueryHandler<ListSalesUsersQuery, IReadOnlyList<SalesUserOptionDto>>
{
    public async Task<IReadOnlyList<SalesUserOptionDto>> Handle(
        ListSalesUsersQuery request,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit <= 0 ? 100 : request.Limit, 1, 300);
        var rows = await directory.ListUsersAsync(limit, cancellationToken);
        return rows
            .Select(r => new SalesUserOptionDto(r.Id, r.DisplayName, r.Email, r.JobTitle))
            .ToArray();
    }
}
