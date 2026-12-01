using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Crm.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Crm.Features.Opportunities;

public sealed record OpportunityDto(
    Guid Id,
    Guid? LeadId,
    string Name,
    string Stage,
    decimal Amount,
    string Currency,
    int Probability,
    DateOnly? ExpectedCloseDate,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record CreateOpportunityCommand(
    Guid? LeadId,
    string Name,
    string Stage,
    decimal Amount,
    string Currency,
    int Probability,
    DateOnly? ExpectedCloseDate,
    string? Notes) : ICommand<OpportunityDto>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.opportunities.create";
}

internal sealed class CreateOpportunityValidator : FluentValidation.AbstractValidator<CreateOpportunityCommand>
{
    public CreateOpportunityValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Stage).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Probability).InclusiveBetween(0, 100);
    }
}

internal sealed class CreateOpportunityHandler(IApplicationDbContext db)
    : ICommandHandler<CreateOpportunityCommand, OpportunityDto>
{
    public async Task<OpportunityDto> Handle(CreateOpportunityCommand request, CancellationToken cancellationToken)
    {
        if (request.LeadId.HasValue)
        {
            var exists = await db.Set<Lead>().AnyAsync(l => l.Id == request.LeadId.Value, cancellationToken);
            if (!exists) throw new NotFoundException("Lead", request.LeadId.Value);
        }

        var opportunity = new Opportunity
        {
            LeadId = request.LeadId,
            Name = request.Name.Trim(),
            Stage = request.Stage.Trim(),
            Amount = request.Amount,
            Currency = request.Currency.Trim().ToUpperInvariant(),
            Probability = request.Probability,
            ExpectedCloseDate = request.ExpectedCloseDate,
            Notes = request.Notes
        };

        db.Set<Opportunity>().Add(opportunity);
        await db.SaveChangesAsync(cancellationToken);

        return opportunity.ToDto();
    }
}

public sealed record ListOpportunitiesQuery(PageRequest Page)
    : IQuery<PagedResult<OpportunityDto>>, ISecuredRequest
{
    public string? RequiredModule => "crm";
    public string? RequiredPermission => "crm.opportunities.read";
}

internal sealed class ListOpportunitiesHandler(IApplicationDbContext db)
    : IQueryHandler<ListOpportunitiesQuery, PagedResult<OpportunityDto>>
{
    public async Task<PagedResult<OpportunityDto>> Handle(ListOpportunitiesQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Opportunity>().AsNoTracking();
        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(o => new OpportunityDto(o.Id, o.LeadId, o.Name, o.Stage, o.Amount, o.Currency,
                o.Probability, o.ExpectedCloseDate, o.Notes, o.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<OpportunityDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

internal static class OpportunityMapping
{
    public static OpportunityDto ToDto(this Opportunity o) => new(o.Id, o.LeadId, o.Name, o.Stage, o.Amount,
        o.Currency, o.Probability, o.ExpectedCloseDate, o.Notes, o.CreatedAt);
}
