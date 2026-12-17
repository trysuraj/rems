using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Messaging.Domain;
using Rems.Modules.Messaging.Features.Messages;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Messaging.Features.Dashboard;

public sealed record MessageChartPointDto(string Label, decimal Value);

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

public sealed record GetMessageDashboardQuery : IQuery<MessageDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.dashboard.read";
}

internal sealed class GetMessageDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetMessageDashboardQuery, MessageDashboardDto>
{
    public async Task<MessageDashboardDto> Handle(
        GetMessageDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var messages = await db.Set<Message>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var templates = await db.Set<MessageTemplate>().AsNoTracking()
            .Select(t => new { t.IsActive })
            .ToListAsync(cancellationToken);

        var byChannel = messages
            .GroupBy(m => m.Channel.ToString())
            .Select(g => new MessageChartPointDto(g.Key, g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToArray();

        var year = today.Year;
        var monthCounts = messages
            .Where(m => m.CreatedAt.Year == year)
            .GroupBy(m => m.CreatedAt.Month)
            .ToDictionary(g => g.Key, g => g.Count());
        var months = Enumerable.Range(1, 12)
            .Select(month => new MessageChartPointDto(
                new DateOnly(year, month, 1).ToString("MMM"),
                monthCounts.GetValueOrDefault(month)))
            .ToArray();

        var recent = messages
            .OrderByDescending(m => m.ModifiedAt ?? m.CreatedAt)
            .ThenByDescending(m => m.Number)
            .Take(5)
            .ToArray();

        var openQueue = messages
            .Where(m => m.Status is MessageStatus.Queued or MessageStatus.Failed)
            .OrderByDescending(m => m.Status == MessageStatus.Failed)
            .ThenBy(m => m.ScheduledFor ?? DateOnly.MaxValue)
            .ThenBy(m => m.CreatedAt)
            .Take(5)
            .ToArray();

        return new MessageDashboardDto(
            messages.Count,
            messages.Count(m => m.Status == MessageStatus.Queued),
            messages.Count(m => m.Status == MessageStatus.Sent),
            messages.Count(m => m.Status == MessageStatus.Failed),
            messages.Count(m => m.Status == MessageStatus.Cancelled),
            templates.Count,
            templates.Count(t => t.IsActive),
            today,
            byChannel,
            months,
            recent.Select(MessageProjection.ListItem).ToArray(),
            openQueue.Select(MessageProjection.ListItem).ToArray());
    }
}
