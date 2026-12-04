using Rems.Modules.Accounting.Features.Shared;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Accounting.Features.Lookups;

public sealed record CustomerOptionDto(Guid Id, string Number, string DisplayName, string? Email);

public sealed record SearchAccountingCustomersQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<CustomerOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.lookups.read";
}

internal sealed class SearchAccountingCustomersHandler(AccountingDirectory directory)
    : IQueryHandler<SearchAccountingCustomersQuery, IReadOnlyList<CustomerOptionDto>>
{
    public async Task<IReadOnlyList<CustomerOptionDto>> Handle(
        SearchAccountingCustomersQuery request,
        CancellationToken cancellationToken)
    {
        var rows = await directory.SearchCustomersAsync(request.Search, request.Limit, cancellationToken);
        return rows.Select(c => new CustomerOptionDto(c.Id, c.Number, c.DisplayName, c.Email)).ToArray();
    }
}
