using System.Text.RegularExpressions;
using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Messaging.Domain;

public enum MessageChannel { Email, Sms, WhatsApp }

public enum MessageStatus { Queued, Sent, Failed, Cancelled }

/// <summary>
/// A reusable message body for a delivery channel. Templates support the placeholders
/// <c>{{name}}</c>, <c>{{recipient}}</c> and <c>{{reference}}</c> which are rendered when a
/// message is composed from the template.
/// </summary>
public sealed class MessageTemplate : AggregateRoot
{
    public const int MaxCodeLength = 40;
    public const int MaxNameLength = 120;
    public const int MaxSubjectLength = 160;
    public const int MaxBodyLength = 4000;
    public const int MaxDescriptionLength = 400;

    private static readonly Regex CodePattern = new(@"^[A-Z0-9_-]+$", RegexOptions.Compiled);

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MessageChannel Channel { get; set; } = MessageChannel.Email;
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public static MessageTemplate Create(
        string code,
        string name,
        MessageChannel channel,
        string? subject,
        string body,
        string? description)
    {
        var cleanCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (cleanCode.Length == 0)
            throw new DomainException("messaging.template.code", "A template code is required.");
        if (cleanCode.Length > MaxCodeLength)
            throw new DomainException("messaging.template.code",
                $"The template code must be {MaxCodeLength} characters or fewer.");
        if (!CodePattern.IsMatch(cleanCode))
            throw new DomainException("messaging.template.code",
                "Use letters, numbers, hyphens or underscores for the template code.");

        Validate(name, channel, subject, body, description);

        return new MessageTemplate
        {
            Code = cleanCode,
            Name = name.Trim(),
            Channel = channel,
            Subject = Clean(subject),
            Body = body.Trim(),
            Description = Clean(description),
            IsActive = true
        };
    }

    public void Update(
        string name,
        MessageChannel channel,
        string? subject,
        string body,
        string? description)
    {
        Validate(name, channel, subject, body, description);

        Name = name.Trim();
        Channel = channel;
        Subject = Clean(subject);
        Body = body.Trim();
        Description = Clean(description);
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string name,
        MessageChannel channel,
        string? subject,
        string body,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("messaging.template.name", "A template name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("messaging.template.name",
                $"The template name must be {MaxNameLength} characters or fewer.");
        if (!Enum.IsDefined(channel))
            throw new DomainException("messaging.template.channel", "Select a valid delivery channel.");

        var cleanSubject = Clean(subject);
        if (channel == MessageChannel.Email && cleanSubject is null)
            throw new DomainException("messaging.template.subject", "An email template requires a subject.");
        if (cleanSubject is { Length: > MaxSubjectLength })
            throw new DomainException("messaging.template.subject",
                $"The subject must be {MaxSubjectLength} characters or fewer.");

        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("messaging.template.body", "A template body is required.");
        if (body.Trim().Length > MaxBodyLength)
            throw new DomainException("messaging.template.body",
                $"The template body must be {MaxBodyLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("messaging.template.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
    }
}

/// <summary>
/// An outbox message addressed to a single recipient. Messages are queued for delivery,
/// then marked sent, failed (and optionally retried back to queued) or cancelled. Every
/// transition appends a <see cref="MessageDeliveryEvent"/> to the message history.
/// </summary>
public sealed class Message : AggregateRoot
{
    public const int MaxRecipientNameLength = 120;
    public const int MaxRecipientAddressLength = 200;
    public const int MaxSubjectLength = 160;
    public const int MaxBodyLength = 4000;
    public const int MaxRelatedToLength = 160;
    public const int MaxFailureReasonLength = 300;
    public const int MaxCancelReasonLength = 300;
    public const int MaxEventNoteLength = 400;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"^\+?[0-9()\s-]+$", RegexOptions.Compiled);

    public string Number { get; set; } = string.Empty;
    public MessageChannel Channel { get; set; } = MessageChannel.Email;
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public Guid? TemplateId { get; set; }
    public string? RelatedTo { get; set; }
    public DateOnly? ScheduledFor { get; set; }
    public MessageStatus Status { get; set; } = MessageStatus.Queued;
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? FailureReason { get; set; }
    public string? CancelReason { get; set; }

    public ICollection<MessageDeliveryEvent> Events { get; set; } = [];

    public static Message Create(
        string number,
        MessageChannel channel,
        string recipientName,
        string recipientAddress,
        string? subject,
        string body,
        Guid? templateId,
        string? relatedTo,
        DateOnly? scheduledFor,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("messaging.message.number", "A message number is required.");

        Validate(channel, recipientName, recipientAddress, subject, body, relatedTo, scheduledFor);

        var message = new Message
        {
            Number = number.Trim().ToUpperInvariant(),
            Channel = channel,
            RecipientName = recipientName.Trim(),
            RecipientAddress = recipientAddress.Trim(),
            Subject = Clean(subject),
            Body = body.Trim(),
            TemplateId = CleanId(templateId),
            RelatedTo = Clean(relatedTo),
            ScheduledFor = scheduledFor,
            Status = MessageStatus.Queued
        };

        message.Events.Add(MessageDeliveryEvent.Create(message.Id, MessageStatus.Queued,
            "Queued for delivery.", now));
        return message;
    }

    public void Update(
        MessageChannel channel,
        string recipientName,
        string recipientAddress,
        string? subject,
        string body,
        Guid? templateId,
        string? relatedTo,
        DateOnly? scheduledFor)
    {
        if (Status != MessageStatus.Queued)
            throw new DomainException("messaging.message.locked", "Only a queued message can be edited.");

        Validate(channel, recipientName, recipientAddress, subject, body, relatedTo, scheduledFor);

        Channel = channel;
        RecipientName = recipientName.Trim();
        RecipientAddress = recipientAddress.Trim();
        Subject = Clean(subject);
        Body = body.Trim();
        TemplateId = CleanId(templateId);
        RelatedTo = Clean(relatedTo);
        ScheduledFor = scheduledFor;
    }

    public void MarkSent(DateTimeOffset now)
    {
        if (Status != MessageStatus.Queued)
            throw new DomainException("messaging.message.not_queued", "Only a queued message can be marked as sent.");

        Status = MessageStatus.Sent;
        SentAt = now;
        FailedAt = null;
        FailureReason = null;
        Events.Add(MessageDeliveryEvent.Create(Id, MessageStatus.Sent, "Delivered to the gateway.", now));
    }

    public void MarkFailed(DateTimeOffset now, string reason)
    {
        if (Status != MessageStatus.Queued)
            throw new DomainException("messaging.message.not_queued", "Only a queued message can be marked as failed.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("messaging.message.failure_reason", "A failure reason is required.");

        var cleanReason = reason.Trim();
        if (cleanReason.Length > MaxFailureReasonLength)
            throw new DomainException("messaging.message.failure_reason",
                $"The failure reason must be {MaxFailureReasonLength} characters or fewer.");

        Status = MessageStatus.Failed;
        FailedAt = now;
        FailureReason = cleanReason;
        Events.Add(MessageDeliveryEvent.Create(Id, MessageStatus.Failed, cleanReason, now));
    }

    public void Retry(DateTimeOffset now)
    {
        if (Status != MessageStatus.Failed)
            throw new DomainException("messaging.message.not_failed", "Only a failed message can be retried.");

        Status = MessageStatus.Queued;
        FailedAt = null;
        FailureReason = null;
        SentAt = null;
        Events.Add(MessageDeliveryEvent.Create(Id, MessageStatus.Queued,
            "Requeued after a failed delivery attempt.", now));
    }

    public void Cancel(DateTimeOffset now, string? reason)
    {
        if (Status is not (MessageStatus.Queued or MessageStatus.Failed))
            throw new DomainException("messaging.message.cannot_cancel",
                "Only a queued or failed message can be cancelled.");

        var cleanReason = Clean(reason);
        if (cleanReason is { Length: > MaxCancelReasonLength })
            throw new DomainException("messaging.message.cancel_reason",
                $"The cancellation reason must be {MaxCancelReasonLength} characters or fewer.");

        Status = MessageStatus.Cancelled;
        CancelledAt = now;
        CancelReason = cleanReason;
        Events.Add(MessageDeliveryEvent.Create(Id, MessageStatus.Cancelled,
            cleanReason ?? "Cancelled by user.", now));
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Guid? CleanId(Guid? id) => id is null || id == Guid.Empty ? null : id;

    private static void Validate(
        MessageChannel channel,
        string recipientName,
        string recipientAddress,
        string? subject,
        string body,
        string? relatedTo,
        DateOnly? scheduledFor)
    {
        if (!Enum.IsDefined(channel))
            throw new DomainException("messaging.message.channel", "Select a valid delivery channel.");
        if (string.IsNullOrWhiteSpace(recipientName))
            throw new DomainException("messaging.message.recipient_name", "A recipient name is required.");
        if (recipientName.Trim().Length > MaxRecipientNameLength)
            throw new DomainException("messaging.message.recipient_name",
                $"The recipient name must be {MaxRecipientNameLength} characters or fewer.");

        ValidateAddress(channel, recipientAddress);

        var cleanSubject = Clean(subject);
        if (channel == MessageChannel.Email && cleanSubject is null)
            throw new DomainException("messaging.message.subject", "An email message requires a subject.");
        if (cleanSubject is { Length: > MaxSubjectLength })
            throw new DomainException("messaging.message.subject",
                $"The subject must be {MaxSubjectLength} characters or fewer.");

        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("messaging.message.body", "A message body is required.");
        if (body.Trim().Length > MaxBodyLength)
            throw new DomainException("messaging.message.body",
                $"The message body must be {MaxBodyLength} characters or fewer.");
        if (relatedTo is not null && relatedTo.Trim().Length > MaxRelatedToLength)
            throw new DomainException("messaging.message.related_to",
                $"The related reference must be {MaxRelatedToLength} characters or fewer.");
        if (scheduledFor.HasValue && scheduledFor.Value == default)
            throw new DomainException("messaging.message.scheduled_for", "The scheduled date is not valid.");
    }

    private static void ValidateAddress(MessageChannel channel, string recipientAddress)
    {
        var address = recipientAddress?.Trim() ?? string.Empty;
        if (address.Length == 0)
            throw new DomainException("messaging.message.recipient_address", "A recipient address is required.");
        if (address.Length > MaxRecipientAddressLength)
            throw new DomainException("messaging.message.recipient_address",
                $"The recipient address must be {MaxRecipientAddressLength} characters or fewer.");

        if (channel == MessageChannel.Email)
        {
            if (!EmailPattern.IsMatch(address))
                throw new DomainException("messaging.message.recipient_address", "Enter a valid email address.");
            return;
        }

        var digits = address.Count(char.IsDigit);
        if (!PhonePattern.IsMatch(address) || digits is < 7 or > 15)
            throw new DomainException("messaging.message.recipient_address",
                "Enter a valid phone number with 7 to 15 digits.");
    }
}

/// <summary>A status transition recorded on a message for delivery tracking.</summary>
public sealed class MessageDeliveryEvent : Entity
{
    public Guid MessageId { get; set; }
    public MessageStatus Status { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public Message? Message { get; set; }

    internal static MessageDeliveryEvent Create(
        Guid messageId,
        MessageStatus status,
        string? note,
        DateTimeOffset occurredAt)
    {
        if (!Enum.IsDefined(status))
            throw new DomainException("messaging.event.status", "Select a valid delivery status.");

        var cleanNote = Message.Clean(note);
        if (cleanNote is { Length: > Message.MaxEventNoteLength })
            throw new DomainException("messaging.event.note",
                $"The event note must be {Message.MaxEventNoteLength} characters or fewer.");

        return new MessageDeliveryEvent
        {
            MessageId = messageId,
            Status = status,
            Note = cleanNote,
            OccurredAt = occurredAt
        };
    }
}

/// <summary>Renders template placeholders for a recipient.</summary>
public static class MessageTemplateRenderer
{
    private static readonly Regex Placeholder = new(@"\{\{\s*(name|recipient|reference)\s*\}\}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Render(string? text, string? recipientName, string? relatedTo)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var name = recipientName?.Trim() ?? string.Empty;
        var reference = relatedTo?.Trim() ?? string.Empty;

        return Placeholder.Replace(text, match =>
        {
            var key = match.Groups[1].Value.ToLowerInvariant();
            return key == "reference" ? reference : name;
        });
    }
}
