using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Accounting.Domain;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Accounting.Features.Reports;

public sealed record AccountingChartPointDto(string Label, decimal Value);

public sealed record RecentJournalDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    decimal Amount,
    string Status,
    string Source);

public sealed record AccountingDashboardDto(
    decimal Receivables,
    decimal Overdue,
    decimal CashThisMonth,
    decimal InvoicedThisMonth,
    decimal RevenueThisMonth,
    int OpenInvoices,
    int OverdueInvoices,
    int DraftJournals,
    IReadOnlyList<AccountingChartPointDto> RevenueByMonth,
    IReadOnlyList<AccountingChartPointDto> ReceivablesAging,
    IReadOnlyList<RecentJournalDto> RecentJournals);

public sealed record GetAccountingDashboardQuery
    : IQuery<AccountingDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "accounting";
    public string? RequiredPermission => "accounting.dashboard.read";
}

internal sealed class GetAccountingDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetAccountingDashboardQuery, AccountingDashboardDto>
{
    public async Task<AccountingDashboardDto> Handle(
        GetAccountingDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var sixMonthStart = monthStart.AddMonths(-5);

        var invoices = await db.Set<SalesInvoice>().AsNoTracking()
            .Where(i => i.Status != InvoiceLifecycle.Draft)
            .Select(i => new
            {
                i.Status,
                i.Date,
                i.DueDate,
                i.Total,
                i.AmountPaid
            })
            .ToListAsync(cancellationToken);

        var open = invoices
            .Where(i => i.Status == InvoiceLifecycle.Issued && i.Total - i.AmountPaid > 0)
            .ToList();

        var receivables = open.Sum(i => i.Total - i.AmountPaid);
        var overdue = open.Where(i => i.DueDate < today).Sum(i => i.Total - i.AmountPaid);

        var receiptsThisMonth = await db.Set<Receipt>().AsNoTracking()
            .Where(r => r.Date >= monthStart && r.Date <= today)
            .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;

        var invoicedThisMonth = invoices
            .Where(i => i.Status == InvoiceLifecycle.Issued && i.Date >= monthStart && i.Date <= today)
            .Sum(i => i.Total);

        var revenueLines = await (
            from line in db.Set<JournalLine>().AsNoTracking()
            join journal in db.Set<JournalEntry>().AsNoTracking() on line.JournalEntryId equals journal.Id
            join account in db.Set<GlAccount>().AsNoTracking() on line.AccountId equals account.Id
            where journal.Status == JournalStatus.Posted
                  && account.Type == AccountType.Revenue
                  && journal.Date >= sixMonthStart
                  && journal.Date <= today
            select new { journal.Date, line.Debit, line.Credit })
            .ToListAsync(cancellationToken);

        var revenueByMonth = new List<AccountingChartPointDto>();
        for (var offset = 0; offset < 6; offset++)
        {
            var month = sixMonthStart.AddMonths(offset);
            var total = revenueLines
                .Where(x => x.Date.Year == month.Year && x.Date.Month == month.Month)
                .Sum(x => x.Credit - x.Debit);
            revenueByMonth.Add(new AccountingChartPointDto(month.ToString("MMM"), total));
        }

        var revenueThisMonth = revenueLines
            .Where(x => x.Date >= monthStart)
            .Sum(x => x.Credit - x.Debit);

        var aging = new List<AccountingChartPointDto>
        {
            new("Current", open.Where(i => i.DueDate >= today).Sum(i => i.Total - i.AmountPaid)),
            new("1–30 days", open.Where(i => i.DueDate < today && i.DueDate >= today.AddDays(-30)).Sum(i => i.Total - i.AmountPaid)),
            new("31–60 days", open.Where(i => i.DueDate < today.AddDays(-30) && i.DueDate >= today.AddDays(-60)).Sum(i => i.Total - i.AmountPaid)),
            new("60+ days", open.Where(i => i.DueDate < today.AddDays(-60)).Sum(i => i.Total - i.AmountPaid))
        };

        var draftJournals = await db.Set<JournalEntry>().AsNoTracking()
            .CountAsync(j => j.Status == JournalStatus.Draft, cancellationToken);

        var recent = await db.Set<JournalEntry>().AsNoTracking()
            .OrderByDescending(j => j.Date)
            .ThenByDescending(j => j.CreatedAt)
            .Take(5)
            .Select(j => new RecentJournalDto(
                j.Id,
                j.Number,
                j.Date,
                j.Description,
                j.TotalDebit,
                j.Status.ToString(),
                j.Source))
            .ToListAsync(cancellationToken);

        return new AccountingDashboardDto(
            JournalEntry.Round(receivables),
            JournalEntry.Round(overdue),
            JournalEntry.Round(receiptsThisMonth),
            JournalEntry.Round(invoicedThisMonth),
            JournalEntry.Round(revenueThisMonth),
            open.Count,
            open.Count(i => i.DueDate < today),
            draftJournals,
            revenueByMonth,
            aging,
            recent);
    }
}
