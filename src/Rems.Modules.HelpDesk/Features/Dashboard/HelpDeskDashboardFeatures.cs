using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.HelpDesk.Domain;
using Rems.Modules.HelpDesk.Features.Knowledge;
using Rems.Modules.HelpDesk.Features.Tickets;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.HelpDesk.Features.Dashboard;

public sealed record HelpDeskChartPointDto(string Label, decimal Value);

public sealed record HelpDeskDashboardDto(
    int TotalTickets,
    int OpenTickets,
    int NewTickets,
    int InProgressTickets,
    int PendingTickets,
    int ResolvedTickets,
    int ClosedTickets,
    int CancelledTickets,
    int CriticalOpenTickets,
    int OpenSlaBreaches,
    int SlaMetTickets,
    int SlaBreachedTickets,
    decimal SlaComplianceRate,
    int TotalArticles,
    int PublishedArticles,
    int DraftArticles,
    int ArchivedArticles,
    int CsatResponses,
    decimal CsatAverage,
    int CsatSatisfied,
    decimal CsatSatisfactionRate,
    DateOnly AsOf,
    IReadOnlyList<HelpDeskChartPointDto> TicketsByStatus,
    IReadOnlyList<HelpDeskChartPointDto> TicketsByPriority,
    IReadOnlyList<HelpDeskChartPointDto> TicketsByMonth,
    IReadOnlyList<HelpDeskChartPointDto> CsatByRating,
    IReadOnlyList<TicketListItemDto> RecentTickets,
    IReadOnlyList<TicketListItemDto> PriorityTickets);

public sealed record GetHelpDeskDashboardQuery : IQuery<HelpDeskDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.dashboard.read";
}

internal sealed class GetHelpDeskDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetHelpDeskDashboardQuery, HelpDeskDashboardDto>
{
    public async Task<HelpDeskDashboardDto> Handle(
        GetHelpDeskDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var today = clock.Today;

        var tickets = await db.Set<SupportTicket>().AsNoTracking().ToListAsync(cancellationToken);
        var articles = await db.Set<KnowledgeArticle>().AsNoTracking()
            .Select(a => new { a.Status })
            .ToListAsync(cancellationToken);
        var csat = await db.Set<CsatResponse>().AsNoTracking()
            .Select(c => new { c.Rating })
            .ToListAsync(cancellationToken);

        var openTickets = tickets.Where(t => t.IsOpen).ToArray();

        var statusOrder = new[]
        {
            TicketStatus.New, TicketStatus.InProgress, TicketStatus.Pending,
            TicketStatus.Resolved, TicketStatus.Closed, TicketStatus.Cancelled
        };
        var ticketsByStatus = statusOrder
            .Select(status => new HelpDeskChartPointDto(
                TicketStatusLabel(status),
                tickets.Count(t => t.Status == status)))
            .ToArray();

        var priorityOrder = new[]
        {
            TicketPriority.Critical, TicketPriority.High, TicketPriority.Medium, TicketPriority.Low
        };
        var ticketsByPriority = priorityOrder
            .Select(priority => new HelpDeskChartPointDto(
                priority.ToString(),
                tickets.Count(t => t.Priority == priority)))
            .ToArray();

        var year = today.Year;
        var ticketMonths = tickets
            .Where(t => t.CreatedAt.Year == year)
            .GroupBy(t => t.CreatedAt.Month)
            .ToDictionary(g => g.Key, g => g.Count());
        var ticketsByMonth = Enumerable.Range(1, 12)
            .Select(month => new HelpDeskChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                ticketMonths.GetValueOrDefault(month)))
            .ToArray();

        var csatByRating = Enumerable.Range(1, 5)
            .Reverse()
            .Select(rating => new HelpDeskChartPointDto(
                $"{rating} star{(rating == 1 ? string.Empty : "s")}",
                csat.Count(c => c.Rating == rating)))
            .ToArray();

        var activeSla = tickets.Where(t => t.Status != TicketStatus.Cancelled).ToArray();
        var slaMet = activeSla.Count(t => t.SlaState(now) == "Met");
        var slaBreached = activeSla.Count(t => t.SlaState(now) == "Breached");
        var slaCompliance = slaMet + slaBreached == 0
            ? 0m
            : Math.Round(slaMet * 100m / (slaMet + slaBreached), 1);
        var openSlaBreaches = openTickets.Count(t => t.SlaState(now) == "Breached");

        var csatCount = csat.Count;
        var csatAverage = csatCount == 0
            ? 0m
            : Math.Round((decimal)csat.Sum(c => c.Rating) / csatCount, 2);
        var csatSatisfied = csat.Count(c => c.Rating >= 4);
        var csatSatisfactionRate = csatCount == 0
            ? 0m
            : Math.Round(csatSatisfied * 100m / csatCount, 1);

        var recentTickets = tickets
            .OrderByDescending(t => t.ModifiedAt ?? t.CreatedAt)
            .ThenByDescending(t => t.Number)
            .Take(5)
            .Select(t => TicketProjection.ListItem(t, now))
            .ToArray();

        var priorityTickets = openTickets
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.ResolutionDueAt)
            .ThenByDescending(t => t.Number)
            .Take(5)
            .Select(t => TicketProjection.ListItem(t, now))
            .ToArray();

        return new HelpDeskDashboardDto(
            tickets.Count,
            openTickets.Length,
            tickets.Count(t => t.Status == TicketStatus.New),
            tickets.Count(t => t.Status == TicketStatus.InProgress),
            tickets.Count(t => t.Status == TicketStatus.Pending),
            tickets.Count(t => t.Status == TicketStatus.Resolved),
            tickets.Count(t => t.Status == TicketStatus.Closed),
            tickets.Count(t => t.Status == TicketStatus.Cancelled),
            openTickets.Count(t => t.Priority == TicketPriority.Critical),
            openSlaBreaches,
            slaMet,
            slaBreached,
            slaCompliance,
            articles.Count,
            articles.Count(a => a.Status == ArticleStatus.Published),
            articles.Count(a => a.Status == ArticleStatus.Draft),
            articles.Count(a => a.Status == ArticleStatus.Archived),
            csatCount,
            csatAverage,
            csatSatisfied,
            csatSatisfactionRate,
            today,
            ticketsByStatus,
            ticketsByPriority,
            ticketsByMonth,
            csatByRating,
            recentTickets,
            priorityTickets);
    }

    private static string TicketStatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.InProgress => "In progress",
        _ => status.ToString()
    };
}
