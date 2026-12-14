using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment.Features.Investors;

public sealed record InvestorDto(
    Guid Id,
    string Number,
    string Name,
    string Type,
    string Status,
    string? Email,
    string? Phone,
    string? Country,
    string? Notes,
    int CommitmentCount,
    decimal CommittedCapital,
    DateTimeOffset? CreatedAt);

public sealed record InvestorListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Type,
    string Status,
    string? Email,
    string? Country,
    int CommitmentCount,
    decimal CommittedCapital);

public sealed record InvestorOptionDto(Guid Id, string Number, string Name, string Status);

internal static class InvestorMappings
{
    public static async Task<(int Count, decimal Committed)> AggregateAsync(
        IApplicationDbContext db,
        Guid investorId,
        CancellationToken cancellationToken)
    {
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => c.InvestorId == investorId)
            .Select(c => new { c.Status, c.Amount })
            .ToListAsync(cancellationToken);

        return (commitments.Count, InvestmentMath.Round(commitments
            .Where(c => c.Status == CommitmentStatus.Active)
            .Sum(c => c.Amount)));
    }
}

public sealed record ListInvestorsQuery(
    string? Search,
    InvestorType? Type,
    InvestorStatus? Status,
    PageRequest Page) : IQuery<PagedResult<InvestorListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investors.read";
}

internal sealed class ListInvestorsHandler(IApplicationDbContext db)
    : IQueryHandler<ListInvestorsQuery, PagedResult<InvestorListItemDto>>
{
    public async Task<PagedResult<InvestorListItemDto>> Handle(
        ListInvestorsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Investor>().AsNoTracking();

        if (request.Type.HasValue) query = query.Where(i => i.Type == request.Type.Value);
        if (request.Status.HasValue) query = query.Where(i => i.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(i => i.Number.Contains(term) || i.Name.Contains(term)
                || (i.Email != null && i.Email.Contains(term))
                || (i.Country != null && i.Country.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var investors = await query
            .OrderBy(i => i.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var investorIds = investors.Select(i => i.Id).ToArray();
        var commitments = await db.Set<Commitment>().AsNoTracking()
            .Where(c => investorIds.Contains(c.InvestorId))
            .Select(c => new { c.InvestorId, c.Status, c.Amount })
            .ToListAsync(cancellationToken);

        var grouped = commitments.GroupBy(c => c.InvestorId)
            .ToDictionary(g => g.Key, g => (
                Count: g.Count(),
                Committed: InvestmentMath.Round(g.Where(c => c.Status == CommitmentStatus.Active)
                    .Sum(c => c.Amount))));

        return new PagedResult<InvestorListItemDto>(
            investors.Select(i =>
            {
                grouped.TryGetValue(i.Id, out var aggregate);
                return new InvestorListItemDto(
                    i.Id,
                    i.Number,
                    i.Name,
                    i.Type.ToString(),
                    i.Status.ToString(),
                    i.Email,
                    i.Country,
                    aggregate.Count,
                    aggregate.Committed);
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetInvestorQuery(Guid Id) : IQuery<InvestorDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investors.read";
}

internal sealed class GetInvestorHandler(IApplicationDbContext db)
    : IQueryHandler<GetInvestorQuery, InvestorDto>
{
    public async Task<InvestorDto> Handle(GetInvestorQuery request, CancellationToken cancellationToken)
    {
        var investor = await db.Set<Investor>().AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Investor", request.Id);

        var aggregate = await InvestorMappings.AggregateAsync(db, investor.Id, cancellationToken);

        return new InvestorDto(
            investor.Id,
            investor.Number,
            investor.Name,
            investor.Type.ToString(),
            investor.Status.ToString(),
            investor.Email,
            investor.Phone,
            investor.Country,
            investor.Notes,
            aggregate.Count,
            aggregate.Committed,
            investor.CreatedAt);
    }
}

public sealed record InvestorOptionsQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<InvestorOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investors.read";
}

internal sealed class InvestorOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<InvestorOptionsQuery, IReadOnlyList<InvestorOptionDto>>
{
    public async Task<IReadOnlyList<InvestorOptionDto>> Handle(
        InvestorOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<Investor>().AsNoTracking()
            .Where(i => i.Status == InvestorStatus.Active);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(i => i.Number.Contains(term) || i.Name.Contains(term));
        }

        return await query
            .OrderBy(i => i.Name)
            .Take(Math.Clamp(request.Limit, 1, 300))
            .Select(i => new InvestorOptionDto(i.Id, i.Number, i.Name, i.Status.ToString()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateInvestorCommand(
    string Name,
    InvestorType Type,
    string? Email,
    string? Phone,
    string? Country,
    string? Notes) : ICommand<InvestorDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investors.create";
}

internal sealed class CreateInvestorValidator : AbstractValidator<CreateInvestorCommand>
{
    public CreateInvestorValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Country).MaximumLength(80);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateInvestorHandler(IApplicationDbContext db)
    : ICommandHandler<CreateInvestorCommand, InvestorDto>
{
    public async Task<InvestorDto> Handle(CreateInvestorCommand request, CancellationToken cancellationToken)
    {
        var number = await InvestmentNumbers.NextInvestorAsync(db, cancellationToken);
        var investor = Investor.Create(number, request.Name, request.Type,
            request.Email, request.Phone, request.Country, request.Notes);

        db.Set<Investor>().Add(investor);
        await db.SaveChangesAsync(cancellationToken);

        return new InvestorDto(
            investor.Id,
            investor.Number,
            investor.Name,
            investor.Type.ToString(),
            investor.Status.ToString(),
            investor.Email,
            investor.Phone,
            investor.Country,
            investor.Notes,
            0,
            0m,
            investor.CreatedAt);
    }
}

public sealed record UpdateInvestorCommand(
    Guid Id,
    string Name,
    InvestorType Type,
    InvestorStatus Status,
    string? Email,
    string? Phone,
    string? Country,
    string? Notes) : ICommand<InvestorDto>, ISecuredRequest
{
    public string? RequiredModule => "investment";
    public string? RequiredPermission => "investment.investors.update";
}

internal sealed class UpdateInvestorValidator : AbstractValidator<UpdateInvestorCommand>
{
    public UpdateInvestorValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Country).MaximumLength(80);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateInvestorHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateInvestorCommand, InvestorDto>
{
    public async Task<InvestorDto> Handle(UpdateInvestorCommand request, CancellationToken cancellationToken)
    {
        var investor = await db.Set<Investor>()
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Investor", request.Id);

        investor.Update(request.Name, request.Type, request.Status,
            request.Email, request.Phone, request.Country, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        var aggregate = await InvestorMappings.AggregateAsync(db, investor.Id, cancellationToken);

        return new InvestorDto(
            investor.Id,
            investor.Number,
            investor.Name,
            investor.Type.ToString(),
            investor.Status.ToString(),
            investor.Email,
            investor.Phone,
            investor.Country,
            investor.Notes,
            aggregate.Count,
            aggregate.Committed,
            investor.CreatedAt);
    }
}
