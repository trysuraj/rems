using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Messaging.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Messaging.Features.Messages;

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

internal static class MessageProjection
{
    public static MessageDeliveryEventDto Event(MessageDeliveryEvent deliveryEvent) =>
        new(
            deliveryEvent.Id,
            deliveryEvent.Status.ToString(),
            deliveryEvent.Note,
            deliveryEvent.OccurredAt);

    public static MessageDto Detail(Message message, IReadOnlyList<MessageDeliveryEventDto> events) =>
        new(
            message.Id,
            message.Number,
            message.Channel.ToString(),
            message.RecipientName,
            message.RecipientAddress,
            message.Subject ?? string.Empty,
            message.Body,
            message.TemplateId,
            message.RelatedTo,
            message.ScheduledFor,
            message.Status.ToString(),
            message.SentAt,
            message.FailedAt,
            message.CancelledAt,
            message.FailureReason,
            message.CancelReason,
            message.CreatedAt,
            message.ModifiedAt,
            events);

    public static MessageDto Detail(Message message) =>
        Detail(message, message.Events
            .OrderBy(e => e.OccurredAt)
            .Select(Event)
            .ToArray());

    public static MessageListItemDto ListItem(Message message) =>
        new(
            message.Id,
            message.Number,
            message.Channel.ToString(),
            message.RecipientName,
            message.RecipientAddress,
            message.Subject ?? string.Empty,
            message.Status.ToString(),
            message.RelatedTo,
            message.ScheduledFor,
            message.SentAt,
            message.FailedAt,
            message.CancelledAt,
            message.ModifiedAt,
            message.CreatedAt);
}

internal static class MessageLoader
{
    public static async Task<Message> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Message>()
            .Include(m => m.Events)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken)
        ?? throw new NotFoundException("Message", id);
}

internal static class MessageNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"MSG-{clock.Today.Year:0000}-";
        var last = await db.Set<Message>()
            .IgnoreQueryFilters()
            .Where(m => m.Number.StartsWith(prefix))
            .OrderByDescending(m => m.Number)
            .Select(m => m.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal static class MessageTemplateResolver
{
    public static async Task<(string? Subject, string Body)> ResolveAsync(
        IApplicationDbContext db,
        Guid? templateId,
        MessageChannel channel,
        string? subject,
        string? body,
        string? recipientName,
        string? relatedTo,
        CancellationToken cancellationToken)
    {
        var template = await ResolveTemplateAsync(db, templateId, channel, cancellationToken);
        if (template is null)
            return (string.IsNullOrWhiteSpace(subject) ? null : subject.Trim(),
                body?.Trim() ?? string.Empty);

        var finalSubject = string.IsNullOrWhiteSpace(subject) ? template.Subject : subject;
        var finalBody = string.IsNullOrWhiteSpace(body) ? template.Body : body;

        var renderedSubject = string.IsNullOrWhiteSpace(finalSubject)
            ? null
            : MessageTemplateRenderer.Render(finalSubject, recipientName, relatedTo);
        var renderedBody = MessageTemplateRenderer.Render(finalBody, recipientName, relatedTo);
        return (renderedSubject, renderedBody);
    }

    /// <summary>Returns the active template after validating channel compatibility, or null when no template is selected.</summary>
    internal static async Task<MessageTemplate?> ResolveTemplateAsync(
        IApplicationDbContext db,
        Guid? templateId,
        MessageChannel channel,
        CancellationToken cancellationToken)
    {
        if (templateId is null || templateId == Guid.Empty) return null;

        var template = await db.Set<MessageTemplate>().AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == templateId.Value, cancellationToken)
            ?? throw new NotFoundException("Message template", templateId.Value);

        if (!template.IsActive)
            throw new DomainException("messaging.template.inactive",
                $"Template {template.Code} is inactive and cannot be used for new messages.");
        if (template.Channel != channel)
            throw new DomainException("messaging.message.template_channel",
                $"Template {template.Code} is for {template.Channel} messages and cannot be used for {channel}.");

        return template;
    }
}

public sealed record ListMessagesQuery(
    string? Search,
    MessageChannel? Channel,
    MessageStatus? Status,
    PageRequest Page) : IQuery<PagedResult<MessageListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.read";
}

internal sealed class ListMessagesHandler(IApplicationDbContext db)
    : IQueryHandler<ListMessagesQuery, PagedResult<MessageListItemDto>>
{
    public async Task<PagedResult<MessageListItemDto>> Handle(
        ListMessagesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Message>().AsNoTracking().AsQueryable();

        if (request.Channel.HasValue) query = query.Where(m => m.Channel == request.Channel.Value);
        if (request.Status.HasValue) query = query.Where(m => m.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(m => m.Number.Contains(term)
                || m.RecipientName.Contains(term)
                || m.RecipientAddress.Contains(term)
                || (m.Subject != null && m.Subject.Contains(term))
                || m.Body.Contains(term)
                || (m.RelatedTo != null && m.RelatedTo.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var messages = await query
            .OrderByDescending(m => m.ModifiedAt ?? m.CreatedAt)
            .ThenByDescending(m => m.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<MessageListItemDto>(
            messages.Select(MessageProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetMessageQuery(Guid Id) : IQuery<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.read";
}

internal sealed class GetMessageHandler(IApplicationDbContext db)
    : IQueryHandler<GetMessageQuery, MessageDto>
{
    public async Task<MessageDto> Handle(GetMessageQuery request, CancellationToken cancellationToken)
    {
        var message = await db.Set<Message>().AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Message", request.Id);

        var events = await db.Set<MessageDeliveryEvent>().AsNoTracking()
            .Where(e => e.MessageId == request.Id)
            .OrderBy(e => e.OccurredAt)
            .Select(e => new MessageDeliveryEventDto(e.Id, e.Status.ToString(), e.Note, e.OccurredAt))
            .ToListAsync(cancellationToken);

        return MessageProjection.Detail(message, events);
    }
}

public sealed record CreateMessageCommand(
    MessageChannel Channel,
    string RecipientName,
    string RecipientAddress,
    string? Subject,
    string? Body,
    Guid? TemplateId,
    string? RelatedTo,
    DateOnly? ScheduledFor) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.create";
}

internal sealed class CreateMessageValidator : AbstractValidator<CreateMessageCommand>
{
    public CreateMessageValidator()
    {
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(Message.MaxRecipientNameLength);
        RuleFor(x => x.RecipientAddress).NotEmpty().MaximumLength(Message.MaxRecipientAddressLength);
        RuleFor(x => x.Subject).MaximumLength(Message.MaxSubjectLength);
        RuleFor(x => x.Body).MaximumLength(Message.MaxBodyLength);
        RuleFor(x => x.Body).NotEmpty()
            .When(x => x.TemplateId is null || x.TemplateId == Guid.Empty)
            .WithMessage("Enter a message body or select a template.");
        RuleFor(x => x.TemplateId).NotEqual(Guid.Empty).When(x => x.TemplateId.HasValue)
            .WithMessage("Select a valid template.");
        RuleFor(x => x.RelatedTo).MaximumLength(Message.MaxRelatedToLength);
    }
}

internal sealed class CreateMessageHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(CreateMessageCommand request, CancellationToken cancellationToken)
    {
        var (subject, body) = await MessageTemplateResolver.ResolveAsync(db, request.TemplateId,
            request.Channel, request.Subject, request.Body, request.RecipientName, request.RelatedTo,
            cancellationToken);
        var number = await MessageNumbers.NextAsync(db, clock, cancellationToken);
        var message = Message.Create(number, request.Channel, request.RecipientName,
            request.RecipientAddress, subject, body, request.TemplateId, request.RelatedTo,
            request.ScheduledFor, clock.UtcNow);

        db.Set<Message>().Add(message);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}

public sealed record UpdateMessageCommand(
    Guid Id,
    MessageChannel Channel,
    string RecipientName,
    string RecipientAddress,
    string? Subject,
    string? Body,
    Guid? TemplateId,
    string? RelatedTo,
    DateOnly? ScheduledFor) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.update";
}

internal sealed class UpdateMessageValidator : AbstractValidator<UpdateMessageCommand>
{
    public UpdateMessageValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(Message.MaxRecipientNameLength);
        RuleFor(x => x.RecipientAddress).NotEmpty().MaximumLength(Message.MaxRecipientAddressLength);
        RuleFor(x => x.Subject).MaximumLength(Message.MaxSubjectLength);
        RuleFor(x => x.Body).MaximumLength(Message.MaxBodyLength);
        RuleFor(x => x.Body).NotEmpty()
            .When(x => x.TemplateId is null || x.TemplateId == Guid.Empty)
            .WithMessage("Enter a message body or select a template.");
        RuleFor(x => x.TemplateId).NotEqual(Guid.Empty).When(x => x.TemplateId.HasValue)
            .WithMessage("Select a valid template.");
        RuleFor(x => x.RelatedTo).MaximumLength(Message.MaxRelatedToLength);
    }
}

internal sealed class UpdateMessageHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(UpdateMessageCommand request, CancellationToken cancellationToken)
    {
        var message = await MessageLoader.LoadAsync(db, request.Id, cancellationToken);
        var (subject, body) = await MessageTemplateResolver.ResolveAsync(db, request.TemplateId,
            request.Channel, request.Subject, request.Body, request.RecipientName, request.RelatedTo,
            cancellationToken);

        message.Update(request.Channel, request.RecipientName, request.RecipientAddress,
            subject, body, request.TemplateId, request.RelatedTo, request.ScheduledFor);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}

public sealed record SendMessageCommand(Guid Id) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.send";
}

internal sealed class SendMessageHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<SendMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        var message = await MessageLoader.LoadAsync(db, request.Id, cancellationToken);
        message.MarkSent(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}

public sealed record FailMessageCommand(Guid Id, string Reason) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.fail";
}

internal sealed class FailMessageValidator : AbstractValidator<FailMessageCommand>
{
    public FailMessageValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(Message.MaxFailureReasonLength);
    }
}

internal sealed class FailMessageHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<FailMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(FailMessageCommand request, CancellationToken cancellationToken)
    {
        var message = await MessageLoader.LoadAsync(db, request.Id, cancellationToken);
        message.MarkFailed(clock.UtcNow, request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}

public sealed record RetryMessageCommand(Guid Id) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.retry";
}

internal sealed class RetryMessageHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RetryMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(RetryMessageCommand request, CancellationToken cancellationToken)
    {
        var message = await MessageLoader.LoadAsync(db, request.Id, cancellationToken);
        message.Retry(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}

public sealed record CancelMessageCommand(Guid Id, string? Reason) : ICommand<MessageDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.messages.cancel";
}

internal sealed class CancelMessageValidator : AbstractValidator<CancelMessageCommand>
{
    public CancelMessageValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(Message.MaxCancelReasonLength)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}

internal sealed class CancelMessageHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelMessageCommand, MessageDto>
{
    public async Task<MessageDto> Handle(CancelMessageCommand request, CancellationToken cancellationToken)
    {
        var message = await MessageLoader.LoadAsync(db, request.Id, cancellationToken);
        message.Cancel(clock.UtcNow, request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        return MessageProjection.Detail(message);
    }
}
