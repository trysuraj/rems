using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.Modules.Accounting.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Accounting.Features.Journals;

public sealed record JournalLineDto(
    Guid Id,
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string? Description,
    decimal Debit,
    decimal Credit);

public sealed record JournalListItemDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    string? Reference,
    string Source,
    string Status,
    string Currency,
    decimal TotalDebit,
    decimal TotalCredit,
    int LineCount,
    DateTimeOffset? PostedAt,
    DateTimeOffset? CreatedAt);

public sealed record JournalDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    string? Reference,
    string Source,
    string Status,
    string Currency,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTimeOffset? PostedAt,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<JournalLineDto> Lines);

public sealed record JournalLineInput(Guid AccountId, string? Description, decimal Debit, decimal Credit);

internal static class JournalMappings
{
    public static JournalLineDto ToDto(JournalLine line) => new(
        line.Id,
        line.AccountId,
        line.AccountCode,
        line.AccountName,
        line.Description,
        line.Debit,
        line.Credit);

    public static JournalListItemDto ToListItem(JournalEntry journal) => new(
        journal.Id,
        journal.Number,
        journal.Date,
        journal.Description,
        journal.Reference,
        journal.Source,
        journal.Status.ToString(),
        journal.Currency,
        journal.TotalDebit,
        journal.TotalCredit,
        journal.Lines.Count,
        journal.PostedAt,
        journal.CreatedAt);

    public static JournalDto ToDto(JournalEntry journal) => new(
        journal.Id,
        journal.Number,
        journal.Date,
        journal.Description,
        journal.Reference,
        journal.Source,
        journal.Status.ToString(),
        journal.Currency,
        journal.TotalDebit,
        journal.TotalCredit,
        journal.PostedAt,
        journal.CreatedAt,
        journal.Lines.OrderBy(l => l.Debit > 0 ? 0 : 1).Select(ToDto).ToArray());
}

public sealed record ListJournalsQuery(
    JournalStatus? Status,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<JournalListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.journals.read";
}

internal sealed class ListJournalsHandler(IApplicationDbContext db)
    : IQueryHandler<ListJournalsQuery, PagedResult<JournalListItemDto>>
{
    public async Task<PagedResult<JournalListItemDto>> Handle(
        ListJournalsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<JournalEntry>().AsNoTracking().Include(j => j.Lines).AsQueryable();

        if (request.Status.HasValue) query = query.Where(j => j.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(j => j.Number.Contains(term)
                || j.Description.Contains(term)
                || (j.Reference != null && j.Reference.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var journals = await query
            .OrderByDescending(j => j.Date)
            .ThenByDescending(j => j.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<JournalListItemDto>(
            journals.Select(JournalMappings.ToListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetJournalQuery(Guid Id) : IQuery<JournalDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.journals.read";
}

internal sealed class GetJournalHandler(IApplicationDbContext db)
    : IQueryHandler<GetJournalQuery, JournalDto>
{
    public async Task<JournalDto> Handle(GetJournalQuery request, CancellationToken cancellationToken)
    {
        var journal = await db.Set<JournalEntry>().AsNoTracking()
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Journal", request.Id);

        return JournalMappings.ToDto(journal);
    }
}

public sealed record CreateJournalCommand(
    DateOnly Date,
    string Description,
    string? Reference,
    string Currency,
    IReadOnlyList<JournalLineInput> Lines) : ICommand<JournalDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.journals.create";
}

internal sealed class CreateJournalValidator : AbstractValidator<CreateJournalCommand>
{
    public CreateJournalValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Reference).MaximumLength(120);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.AccountId).NotEmpty();
            line.RuleFor(x => x.Description).MaximumLength(300);
            line.RuleFor(x => x.Debit).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.Credit).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreateJournalHandler(
    IApplicationDbContext db,
    IClock clock) : ICommandHandler<CreateJournalCommand, JournalDto>
{
    public async Task<JournalDto> Handle(CreateJournalCommand request, CancellationToken cancellationToken)
    {
        var ids = request.Lines.Select(l => l.AccountId).Distinct().ToArray();
        var accounts = await db.Set<GlAccount>()
            .Where(a => ids.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        if (accounts.Count != ids.Length)
            throw new NotFoundException("Account", ids.First(id => !accounts.ContainsKey(id)));

        if (accounts.Values.Any(a => !a.IsActive || !a.IsPostable))
            throw new ConflictException("Journal lines can only post to active, postable accounts.");

        var lines = request.Lines.Select(input =>
        {
            var account = accounts[input.AccountId];
            return JournalLine.Create(
                account.Id,
                account.Code,
                account.Name,
                input.Description,
                input.Debit,
                input.Credit);
        }).ToList();

        var now = clock.UtcNow;
        var date = request.Date == default ? DateOnly.FromDateTime(now.UtcDateTime) : request.Date;
        var number = await AccountingNumbers.NextJournalAsync(db, date, cancellationToken);

        var journal = JournalEntry.Create(
            number,
            date,
            request.Description,
            request.Reference,
            request.Currency,
            "Manual",
            null,
            now);

        journal.ReplaceLines(lines);
        db.Set<JournalEntry>().Add(journal);
        await db.SaveChangesAsync(cancellationToken);

        return JournalMappings.ToDto(journal);
    }
}

public sealed record PostJournalCommand(Guid Id) : ICommand<JournalDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.journals.post";
}

internal sealed class PostJournalHandler(
    IApplicationDbContext db,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<PostJournalCommand, JournalDto>
{
    public async Task<JournalDto> Handle(PostJournalCommand request, CancellationToken cancellationToken)
    {
        var journal = await db.Set<JournalEntry>()
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Journal", request.Id);

        journal.Post(clock.UtcNow, currentUser.UserId);
        await db.SaveChangesAsync(cancellationToken);

        return JournalMappings.ToDto(journal);
    }
}

public sealed record DeleteJournalCommand(Guid Id) : ICommand<bool>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.journals.create";
}

internal sealed class DeleteJournalHandler(IApplicationDbContext db)
    : ICommandHandler<DeleteJournalCommand, bool>
{
    public async Task<bool> Handle(DeleteJournalCommand request, CancellationToken cancellationToken)
    {
        var journal = await db.Set<JournalEntry>()
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Journal", request.Id);

        if (journal.Status == JournalStatus.Posted)
            throw new ConflictException("Posted journals cannot be deleted; reverse them with a new journal.");

        db.Set<JournalEntry>().Remove(journal);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
