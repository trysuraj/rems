using Dapper;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Customers.Features.Customers;
using Rems.Modules.Customers.Features.Interactions;
using Rems.Modules.Customers.Features.Kyc;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Customers.Features.Customer360;

public sealed record LinkedLeadDto(
    Guid Id,
    string Name,
    string? Email,
    string? Phone,
    string Status,
    string? Source,
    DateTimeOffset? ConvertedAt);

public sealed record LinkedReservationDto(
    Guid Id,
    string Reference,
    string PlotNumber,
    string DevelopmentName,
    string Status,
    DateTimeOffset ExpiresAt,
    decimal DepositAmount,
    string Currency);

public sealed record CustomerStatsDto(
    int Interactions,
    int OpenFollowUps,
    int ActiveReservations,
    int LinkedLeads);

public sealed record Customer360Dto(
    CustomerDto Customer,
    IReadOnlyList<KycDocumentDto> KycDocuments,
    IReadOnlyList<InteractionDto> RecentInteractions,
    IReadOnlyList<LinkedLeadDto> Leads,
    IReadOnlyList<LinkedReservationDto> Reservations,
    CustomerStatsDto Stats);

public sealed record GetCustomer360Query(Guid Id) : IQuery<Customer360Dto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.read";
}

internal sealed class GetCustomer360Handler(
    IApplicationDbContext db,
    ISqlConnectionFactory connections,
    IAccessService access,
    ICurrentUser currentUser,
    IClock clock) : IQueryHandler<GetCustomer360Query, Customer360Dto>
{
    public async Task<Customer360Dto> Handle(GetCustomer360Query request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>().AsNoTracking()
            .Include(c => c.KycDocuments)
            .Include(c => c.Interactions)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Customer", request.Id);

        var reveal = await SensitiveAccess.CanRevealAsync(access, currentUser, cancellationToken);

        using var connection = connections.Create();

        var leads = (await connection.QueryAsync<LinkedLeadRow>(new CommandDefinition(
            """
            SELECT l.Id,
                   LTRIM(RTRIM(CONCAT(l.FirstName, ' ', l.LastName))) AS Name,
                   l.Email,
                   l.Phone,
                   l.Status,
                   l.Source,
                   l.ConvertedAt
            FROM crm.Leads AS l
            WHERE l.IsDeleted = 0
              AND (l.ConvertedCustomerId = @CustomerId
                   OR (@Email IS NOT NULL AND l.Email = @Email))
            ORDER BY l.CreatedAt DESC
            """,
            new { CustomerId = customer.Id, customer.Email },
            cancellationToken: cancellationToken))).Select(r => new LinkedLeadDto(
                r.Id, r.Name, r.Email, r.Phone, r.Status, r.Source, r.ConvertedAt)).ToArray();

        var reservations = (await connection.QueryAsync<LinkedReservationRow>(new CommandDefinition(
            """
            SELECT r.Id,
                   r.Reference,
                   p.PlotNumber,
                   d.Name AS DevelopmentName,
                   r.Status,
                   r.ExpiresAt,
                   r.DepositAmount,
                   r.Currency
            FROM prop.Reservations AS r
            INNER JOIN prop.Plots AS p ON p.Id = r.PlotId
            INNER JOIN prop.Developments AS d ON d.Id = p.DevelopmentId
            WHERE r.IsDeleted = 0
              AND (r.CustomerId = @CustomerId
                   OR (@Email IS NOT NULL AND r.CustomerEmail = @Email))
            ORDER BY r.ReservedAt DESC
            """,
            new { CustomerId = customer.Id, customer.Email },
            cancellationToken: cancellationToken))).Select(r => new LinkedReservationDto(
                r.Id, r.Reference, r.PlotNumber, r.DevelopmentName, r.Status, r.ExpiresAt, r.DepositAmount, r.Currency)).ToArray();

        var interactions = customer.Interactions
            .OrderByDescending(i => i.OccurredAt)
            .Take(20)
            .Select(i => i.ToDto())
            .ToArray();

        var now = clock.UtcNow;
        var stats = new CustomerStatsDto(
            customer.Interactions.Count,
            customer.Interactions.Count(i => i.FollowUpAt.HasValue && i.FollowUpAt > now),
            reservations.Count(r => r.Status == "Active"),
            leads.Length);

        return new Customer360Dto(
            customer.ToDto(reveal),
            customer.KycDocuments
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => d.ToDto())
                .ToArray(),
            interactions,
            leads,
            reservations,
            stats);
    }

    private sealed class LinkedLeadRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Source { get; set; }
        public DateTimeOffset? ConvertedAt { get; set; }
    }

    private sealed class LinkedReservationRow
    {
        public Guid Id { get; set; }
        public string Reference { get; set; } = string.Empty;
        public string PlotNumber { get; set; } = string.Empty;
        public string DevelopmentName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTimeOffset ExpiresAt { get; set; }
        public decimal DepositAmount { get; set; }
        public string Currency { get; set; } = string.Empty;
    }
}
