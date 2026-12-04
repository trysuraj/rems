using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Accounting.Features.Accounts;

public sealed record AccountDto(
    Guid Id,
    string Code,
    string Name,
    string Type,
    string? Description,
    string? ParentCode,
    bool IsPostable,
    bool IsActive,
    decimal DebitTotal,
    decimal CreditTotal,
    decimal Balance,
    int LineCount);

public sealed record AccountOptionDto(Guid Id, string Code, string Name, string Type);

public sealed record TrialBalanceRowDto(
    string Code,
    string Name,
    string Type,
    decimal Debit,
    decimal Credit,
    decimal Balance);

public sealed record TrialBalanceDto(
    DateOnly? From,
    DateOnly? To,
    IReadOnlyList<TrialBalanceRowDto> Rows,
    decimal TotalDebit,
    decimal TotalCredit);

public sealed record ListAccountsQuery(string? Search, AccountType? Type, bool IncludeInactive)
    : IQuery<IReadOnlyList<AccountDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.accounts.read";
}

internal sealed class ListAccountsHandler(IApplicationDbContext db)
    : IQueryHandler<ListAccountsQuery, IReadOnlyList<AccountDto>>
{
    public async Task<IReadOnlyList<AccountDto>> Handle(ListAccountsQuery request, CancellationToken cancellationToken)
    {
        var query = db.Set<GlAccount>().AsNoTracking();

        if (!request.IncludeInactive) query = query.Where(a => a.IsActive);
        if (request.Type.HasValue) query = query.Where(a => a.Type == request.Type.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => a.Code.Contains(term) || a.Name.Contains(term));
        }

        var accounts = await query.OrderBy(a => a.Code).ToListAsync(cancellationToken);

        var sums = await db.Set<JournalLine>().AsNoTracking()
            .Where(l => l.JournalEntry!.Status == JournalStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.Debit),
                Credit = g.Sum(x => x.Credit),
                Count = g.Count()
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        return accounts.Select(account =>
        {
            sums.TryGetValue(account.Id, out var sum);
            var debit = sum?.Debit ?? 0m;
            var credit = sum?.Credit ?? 0m;
            var balance = account.IsDebitNormal ? debit - credit : credit - debit;
            return new AccountDto(
                account.Id,
                account.Code,
                account.Name,
                account.Type.ToString(),
                account.Description,
                account.ParentCode,
                account.IsPostable,
                account.IsActive,
                JournalEntry.Round(debit),
                JournalEntry.Round(credit),
                JournalEntry.Round(balance),
                sum?.Count ?? 0);
        }).ToArray();
    }
}

public sealed record AccountOptionsQuery(bool PostableOnly)
    : IQuery<IReadOnlyList<AccountOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.accounts.read";
}

internal sealed class AccountOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<AccountOptionsQuery, IReadOnlyList<AccountOptionDto>>
{
    public async Task<IReadOnlyList<AccountOptionDto>> Handle(
        AccountOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<GlAccount>().AsNoTracking().Where(a => a.IsActive);
        if (request.PostableOnly) query = query.Where(a => a.IsPostable);

        return await query
            .OrderBy(a => a.Code)
            .Select(a => new AccountOptionDto(a.Id, a.Code, a.Name, a.Type.ToString()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateAccountCommand(
    string Code,
    string Name,
    AccountType Type,
    string? Description,
    string? ParentCode,
    bool IsPostable) : ICommand<AccountDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.accounts.create";
}

internal sealed class CreateAccountValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.ParentCode).MaximumLength(20);
    }
}

internal sealed class CreateAccountHandler(IApplicationDbContext db)
    : ICommandHandler<CreateAccountCommand, AccountDto>
{
    public async Task<AccountDto> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Set<GlAccount>().IgnoreQueryFilters().AnyAsync(a => a.Code == code, cancellationToken))
            throw new ConflictException($"An account with code {code} already exists.");

        if (!string.IsNullOrWhiteSpace(request.ParentCode))
        {
            var parent = request.ParentCode.Trim().ToUpperInvariant();
            if (!await db.Set<GlAccount>().AnyAsync(a => a.Code == parent, cancellationToken))
                throw new NotFoundException("Parent account", parent);
        }

        var account = GlAccount.Create(
            request.Code,
            request.Name,
            request.Type,
            request.Description,
            request.ParentCode,
            request.IsPostable);

        db.Set<GlAccount>().Add(account);
        await db.SaveChangesAsync(cancellationToken);

        return new AccountDto(
            account.Id,
            account.Code,
            account.Name,
            account.Type.ToString(),
            account.Description,
            account.ParentCode,
            account.IsPostable,
            account.IsActive,
            0m, 0m, 0m, 0);
    }
}

public sealed record UpdateAccountCommand(
    Guid Id,
    string Name,
    string? Description,
    string? ParentCode,
    bool IsPostable,
    bool IsActive) : ICommand<AccountDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.accounts.update";
}

internal sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.ParentCode).MaximumLength(20);
    }
}

internal sealed class UpdateAccountHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateAccountCommand, AccountDto>
{
    public async Task<AccountDto> Handle(UpdateAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await db.Set<GlAccount>().FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Account", request.Id);

        if (!string.IsNullOrWhiteSpace(request.ParentCode))
        {
            var parent = request.ParentCode.Trim().ToUpperInvariant();
            if (string.Equals(parent, account.Code, StringComparison.OrdinalIgnoreCase))
                throw new ConflictException("An account cannot be its own parent.");
            if (!await db.Set<GlAccount>().AnyAsync(a => a.Code == parent, cancellationToken))
                throw new NotFoundException("Parent account", parent);
        }

        account.Update(request.Name, request.Description, request.ParentCode, request.IsPostable, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);

        var sums = await db.Set<JournalLine>().AsNoTracking()
            .Where(l => l.AccountId == account.Id && l.JournalEntry!.Status == JournalStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit), Count = g.Count() })
            .FirstOrDefaultAsync(cancellationToken);

        var debit = sums?.Debit ?? 0m;
        var credit = sums?.Credit ?? 0m;
        return new AccountDto(
            account.Id,
            account.Code,
            account.Name,
            account.Type.ToString(),
            account.Description,
            account.ParentCode,
            account.IsPostable,
            account.IsActive,
            JournalEntry.Round(debit),
            JournalEntry.Round(credit),
            JournalEntry.Round(account.IsDebitNormal ? debit - credit : credit - debit),
            sums?.Count ?? 0);
    }
}

public sealed record GetTrialBalanceQuery(DateOnly? From, DateOnly? To)
    : IQuery<TrialBalanceDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.reports.read";
}

internal sealed class GetTrialBalanceHandler(IApplicationDbContext db)
    : IQueryHandler<GetTrialBalanceQuery, TrialBalanceDto>
{
    public async Task<TrialBalanceDto> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        var query =
            from line in db.Set<JournalLine>().AsNoTracking()
            join journal in db.Set<JournalEntry>().AsNoTracking() on line.JournalEntryId equals journal.Id
            join account in db.Set<GlAccount>().AsNoTracking() on line.AccountId equals account.Id
            where journal.Status == JournalStatus.Posted
            select new { line, journal, account };

        if (request.From.HasValue) query = query.Where(x => x.journal.Date >= request.From.Value);
        if (request.To.HasValue) query = query.Where(x => x.journal.Date <= request.To.Value);

        var rows = await query
            .GroupBy(x => new { x.account.Code, x.account.Name, x.account.Type })
            .Select(g => new
            {
                g.Key.Code,
                g.Key.Name,
                Type = g.Key.Type,
                Debit = g.Sum(x => x.line.Debit),
                Credit = g.Sum(x => x.line.Credit)
            })
            .OrderBy(x => x.Code)
            .ToListAsync(cancellationToken);

        var mapped = rows.Select(row =>
        {
            var debitNormal = row.Type is AccountType.Asset or AccountType.Expense;
            var balance = debitNormal ? row.Debit - row.Credit : row.Credit - row.Debit;
            return new TrialBalanceRowDto(
                row.Code,
                row.Name,
                row.Type.ToString(),
                JournalEntry.Round(row.Debit),
                JournalEntry.Round(row.Credit),
                JournalEntry.Round(balance));
        }).ToArray();

        return new TrialBalanceDto(
            request.From,
            request.To,
            mapped,
            JournalEntry.Round(mapped.Sum(x => x.Debit)),
            JournalEntry.Round(mapped.Sum(x => x.Credit)));
    }
}
