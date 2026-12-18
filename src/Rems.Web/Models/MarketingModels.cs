namespace Rems.Web.Models;

public sealed record MarketingChartPointDto(string Label, decimal Value);

public sealed record AudienceDto(
    Guid Id,
    string Code,
    string Name,
    string Segment,
    string? Description,
    int EstimatedSize,
    bool IsActive,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record AudienceOptionDto(
    Guid Id,
    string Code,
    string Name,
    string Segment,
    bool IsActive);

public sealed record CampaignDto(
    Guid Id,
    string Number,
    string Name,
    string Channel,
    string Objective,
    Guid? AudienceId,
    string? AudienceName,
    string? Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    decimal ActualSpend,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    string? Description,
    string? Notes,
    string Status,
    DateTimeOffset? ScheduledAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record CampaignListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Channel,
    string Objective,
    string Status,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    decimal ActualSpend,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset? CreatedAt);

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
