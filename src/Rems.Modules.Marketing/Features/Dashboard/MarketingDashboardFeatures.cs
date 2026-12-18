using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Marketing.Domain;
using Rems.Modules.Marketing.Features.Campaigns;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Marketing.Features.Dashboard;

public sealed record MarketingChartPointDto(string Label, decimal Value);

public sealed record MarketingDashboardDto(
    int TotalCampaigns,
    int ActiveCampaigns,
    int CompletedCampaigns,
    int TotalAudiences,
    int ActiveAudiences,
    decimal TotalBudget,
    decimal TotalSpend,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    DateOnly AsOf,
    IReadOnlyList<MarketingChartPointDto> CampaignsByChannel,
    IReadOnlyList<MarketingChartPointDto> SpendByMonth,
    IReadOnlyList<CampaignListItemDto> RecentCampaigns,
    IReadOnlyList<CampaignListItemDto> TopCampaigns);

public sealed record GetMarketingDashboardQuery : IQuery<MarketingDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.dashboard.read";
}

internal sealed class GetMarketingDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetMarketingDashboardQuery, MarketingDashboardDto>
{
    public async Task<MarketingDashboardDto> Handle(
        GetMarketingDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var campaigns = await db.Set<Campaign>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var audiences = await db.Set<MarketingAudience>().AsNoTracking()
            .Select(a => new { a.IsActive })
            .ToListAsync(cancellationToken);

        var byChannel = campaigns
            .GroupBy(c => c.Channel.ToString())
            .Select(g => new MarketingChartPointDto(g.Key, g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToArray();

        var year = today.Year;
        var monthSpend = campaigns
            .Where(c => c.StartDate.Year == year)
            .GroupBy(c => c.StartDate.Month)
            .ToDictionary(g => g.Key, g => g.Sum(c => c.ActualSpend));
        var months = Enumerable.Range(1, 12)
            .Select(month => new MarketingChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                monthSpend.GetValueOrDefault(month)))
            .ToArray();

        var recent = campaigns
            .OrderByDescending(c => c.ModifiedAt ?? c.CreatedAt)
            .ThenByDescending(c => c.Number)
            .Take(5)
            .ToArray();

        var top = campaigns
            .Where(c => c.AttributedRevenue > 0)
            .OrderByDescending(c => c.AttributedRevenue)
            .ThenBy(c => c.Number)
            .Take(5)
            .ToArray();

        return new MarketingDashboardDto(
            campaigns.Count,
            campaigns.Count(c => c.Status == CampaignStatus.Active),
            campaigns.Count(c => c.Status == CampaignStatus.Completed),
            audiences.Count,
            audiences.Count(a => a.IsActive),
            campaigns.Sum(c => c.Budget),
            campaigns.Sum(c => c.ActualSpend),
            campaigns.Sum(c => c.LeadsGenerated),
            campaigns.Sum(c => c.Conversions),
            campaigns.Sum(c => c.AttributedRevenue),
            today,
            byChannel,
            months,
            recent.Select(CampaignProjection.ListItem).ToArray(),
            top.Select(CampaignProjection.ListItem).ToArray());
    }
}
