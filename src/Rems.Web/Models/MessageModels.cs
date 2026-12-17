namespace Rems.Web.Models;

public sealed record MessageChartPointDto(string Label, decimal Value);

public sealed record MessageTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string Channel,
    string? Subject,
    string Body,
    string? Description,
    bool IsActive,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record MessageTemplateOptionDto(
    Guid Id,
    string Code,
    string Name,
    string Channel,
    string? Subject,
    string Body);

public sealed record MessageDeliveryEventDto(
    Guid Id,
    string Status,
    string? Note,
    DateTimeOffset OccurredAt);

public sealed record MessageListItemDto(
    Guid Id,
    string Number,
    string Channel,
    string RecipientName,
    string RecipientAddress,
    string Subject,
    string Status,
    string? RelatedTo,
    DateOnly? ScheduledFor,
    DateTimeOffset? SentAt,
    DateTimeOffset? FailedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset CreatedAt);

public sealed record MessageDto(
    Guid Id,
    string Number,
    string Channel,
    string RecipientName,
    string RecipientAddress,
    string Subject,
    string Body,
    Guid? TemplateId,
    string? RelatedTo,
    DateOnly? ScheduledFor,
    string Status,
    DateTimeOffset? SentAt,
    DateTimeOffset? FailedAt,
    DateTimeOffset? CancelledAt,
    string? FailureReason,
    string? CancelReason,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt,
    IReadOnlyList<MessageDeliveryEventDto> Events);

public sealed record MessageDashboardDto(
    int TotalMessages,
    int Queued,
    int Sent,
    int Failed,
    int Cancelled,
    int TotalTemplates,
    int ActiveTemplates,
    DateOnly AsOf,
    IReadOnlyList<MessageChartPointDto> MessagesByChannel,
    IReadOnlyList<MessageChartPointDto> MessagesByMonth,
    IReadOnlyList<MessageListItemDto> RecentMessages,
    IReadOnlyList<MessageListItemDto> OpenQueue);
