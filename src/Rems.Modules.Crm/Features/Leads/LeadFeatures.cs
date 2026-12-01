using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Crm.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Crm.Features.Leads;

public sealed record LeadDto(
    Guid Id,
    string FullName,
    string? Email,
    string? Phone,
    string Source,
    string Status,
    int Score,
    string? Interest,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Currency,
    bool MarketingConsent,
    Guid? ConvertedCustomerId,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record CreateLeadCommand(
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    LeadSourceType Source,
    string? Interest,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Currency,
    bool MarketingConsent,
    string? Notes) : ICommand<LeadDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.leads.create";
}

internal sealed class CreateLeadValidator : FluentValidation.AbstractValidator<CreateLeadCommand>
{
    public CreateLeadValidator()
    {
        RuleFor(x => x.FirstName).MaximumLength(80);
        RuleFor(x => x.LastName).MaximumLength(80);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Interest).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.BudgetMin).GreaterThanOrEqualTo(0).When(x => x.BudgetMin.HasValue);
        RuleFor(x => x.BudgetMax).GreaterThanOrEqualTo(0).When(x => x.BudgetMax.HasValue);
    }
}

internal sealed class CreateLeadHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateLeadCommand, LeadDto>
{
    public async Task<LeadDto> Handle(CreateLeadCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var duplicate = await db.Set<Lead>().AnyAsync(
                l => l.Email == email && l.Status != LeadStatus.Merged, cancellationToken);
            if (duplicate) throw new ConflictException($"A lead with email '{email}' already exists.");
        }

        var lead = Lead.Create(request.FirstName, request.LastName, request.Email, request.Phone,
            request.Source, request.Interest, request.BudgetMin, request.BudgetMax);
        lead.Currency = request.Currency.Trim().ToUpperInvariant();
        lead.MarketingConsent = request.MarketingConsent;
        lead.Notes = request.Notes;
        lead.OwnerUserId = currentUser.UserId;
        lead.Score = 20;

        db.Set<Lead>().Add(lead);
        await db.SaveChangesAsync(cancellationToken);

        return lead.ToDto();
    }
}

public sealed record ListLeadsQuery(LeadStatus? Status, string? Search, PageRequest Page)
    : IQuery<PagedResult<LeadDto>>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.leads.read";
}

internal sealed class ListLeadsHandler(IApplicationDbContext db)
    : IQueryHandler<ListLeadsQuery, PagedResult<LeadDto>>
{
    public async Task<PagedResult<LeadDto>> Handle(ListLeadsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Lead>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(l => l.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(l =>
                l.FirstName.Contains(term) || l.LastName.Contains(term) ||
                (l.Email != null && l.Email.Contains(term)) ||
                (l.Phone != null && l.Phone.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(l => new LeadDto(l.Id, l.FirstName + " " + l.LastName, l.Email, l.Phone, l.Source.ToString(),
                l.Status.ToString(), l.Score, l.Interest, l.BudgetMin, l.BudgetMax, l.Currency,
                l.MarketingConsent, l.ConvertedCustomerId, l.Notes, l.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<LeadDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetLeadQuery(Guid Id) : IQuery<LeadDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.leads.read";
}

internal sealed class GetLeadHandler(IApplicationDbContext db) : IQueryHandler<GetLeadQuery, LeadDto>
{
    public async Task<LeadDto> Handle(GetLeadQuery request, CancellationToken cancellationToken)
    {
        var lead = await db.Set<Lead>().AsNoTracking().FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Lead", request.Id);

        return lead.ToDto();
    }
}

public sealed record ChangeLeadStatusCommand(Guid Id, LeadStatus Status, string? Reason)
    : ICommand<LeadDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.leads.update";
}

internal sealed class ChangeLeadStatusHandler(IApplicationDbContext db)
    : ICommandHandler<ChangeLeadStatusCommand, LeadDto>
{
    public async Task<LeadDto> Handle(ChangeLeadStatusCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Set<Lead>().FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Lead", request.Id);

        lead.ChangeStatus(request.Status, request.Reason);
        if (request.Status == LeadStatus.Won) lead.Score = Math.Max(lead.Score, 90);
        await db.SaveChangesAsync(cancellationToken);

        return lead.ToDto();
    }
}

public sealed record ConvertLeadCommand(Guid Id) : ICommand<LeadDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.leads.convert";
}

internal sealed class ConvertLeadHandler(
    IApplicationDbContext db,
    ICustomerProvisioner customers,
    IClock clock)
    : ICommandHandler<ConvertLeadCommand, LeadDto>
{
    public async Task<LeadDto> Handle(ConvertLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Set<Lead>().FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Lead", request.Id);

        if (lead.ConvertedCustomerId is { } alreadyLinked)
        {
            // Idempotent: a retried conversion returns the existing customer link.
            lead.Convert(alreadyLinked, lead.ConvertedAt ?? clock.UtcNow);
            return lead.ToDto();
        }

        var customerId = await customers.ProvisionFromLeadAsync(
            new CustomerProvisionRequest(
                lead.Id,
                lead.FirstName,
                lead.LastName,
                lead.Email,
                lead.Phone,
                lead.Currency,
                lead.Interest,
                lead.OwnerUserId),
            cancellationToken);

        lead.Convert(customerId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return lead.ToDto();
    }
}

internal static class LeadMapping
{
    public static LeadDto ToDto(this Lead lead) => new(
        lead.Id, lead.FullName, lead.Email, lead.Phone, lead.Source.ToString(), lead.Status.ToString(),
        lead.Score, lead.Interest, lead.BudgetMin, lead.BudgetMax, lead.Currency, lead.MarketingConsent,
        lead.ConvertedCustomerId, lead.Notes, lead.CreatedAt);
}
