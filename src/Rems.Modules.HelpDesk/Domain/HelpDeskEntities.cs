using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.HelpDesk.Domain;

public enum TicketPriority { Low, Medium, High, Critical }

public enum TicketChannel { Email, Phone, Portal, WalkIn }

public enum TicketStatus { New, InProgress, Pending, Resolved, Closed, Cancelled }

public enum ArticleStatus { Draft, Published, Archived }

/// <summary>
/// Response and resolution targets by priority. Deadlines are stored on each ticket so
/// SLA performance stays stable even if these targets are tuned later.
/// </summary>
public static class TicketSlaPolicy
{
    public static TimeSpan ResponseTarget(TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => TimeSpan.FromHours(2),
        TicketPriority.High => TimeSpan.FromHours(4),
        TicketPriority.Medium => TimeSpan.FromHours(8),
        _ => TimeSpan.FromHours(24)
    };

    public static TimeSpan ResolutionTarget(TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => TimeSpan.FromHours(8),
        TicketPriority.High => TimeSpan.FromHours(24),
        TicketPriority.Medium => TimeSpan.FromHours(48),
        _ => TimeSpan.FromHours(72)
    };
}

/// <summary>
/// A customer support ticket. Tickets move New -> InProgress -> Resolved -> Closed,
/// may wait in Pending while in progress, can be reopened from Resolved/Closed and
/// cancelled from any open state. Codes are generated as TKT-YYYY-####.
/// </summary>
public sealed class SupportTicket : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxSubjectLength = 160;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCategoryLength = 80;
    public const int MaxRequesterNameLength = 120;
    public const int MaxRequesterEmailLength = 160;
    public const int MaxAssigneeLength = 120;
    public const int MaxReasonLength = 300;
    public const int MaxResolutionLength = 1000;

    public string Number { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketChannel Channel { get; set; } = TicketChannel.Email;
    public string RequesterName { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    public string? Assignee { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public DateTimeOffset ResponseDueAt { get; set; }
    public DateTimeOffset ResolutionDueAt { get; set; }
    public DateTimeOffset? FirstRespondedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? PendingReason { get; set; }
    public string? ResolutionSummary { get; set; }

    public bool IsOpen => Status is TicketStatus.New or TicketStatus.InProgress or TicketStatus.Pending;

    public static SupportTicket Create(
        string number,
        string subject,
        string description,
        string? category,
        TicketPriority priority,
        TicketChannel channel,
        string requesterName,
        string requesterEmail,
        string? assignee,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("helpdesk.ticket.number", "A ticket number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("helpdesk.ticket.number",
                $"The ticket number must be {MaxNumberLength} characters or fewer.");

        Validate(subject, description, category, priority, channel, requesterName, requesterEmail, assignee);

        return new SupportTicket
        {
            Number = number.Trim().ToUpperInvariant(),
            Subject = subject.Trim(),
            Description = description.Trim(),
            Category = Clean(category) ?? "General",
            Priority = priority,
            Channel = channel,
            RequesterName = requesterName.Trim(),
            RequesterEmail = requesterEmail.Trim(),
            Assignee = Clean(assignee),
            Status = TicketStatus.New,
            ResponseDueAt = now + TicketSlaPolicy.ResponseTarget(priority),
            ResolutionDueAt = now + TicketSlaPolicy.ResolutionTarget(priority)
        };
    }

    public void Update(
        string subject,
        string description,
        string? category,
        TicketPriority priority,
        TicketChannel channel,
        string requesterName,
        string requesterEmail,
        string? assignee,
        DateTimeOffset now)
    {
        if (Status is TicketStatus.Closed or TicketStatus.Cancelled)
            throw new DomainException("helpdesk.ticket.locked",
                "Closed or cancelled tickets cannot be edited.");

        Validate(subject, description, category, priority, channel, requesterName, requesterEmail, assignee);

        var priorityChanged = Priority != priority;
        Subject = subject.Trim();
        Description = description.Trim();
        Category = Clean(category) ?? "General";
        Priority = priority;
        Channel = channel;
        RequesterName = requesterName.Trim();
        RequesterEmail = requesterEmail.Trim();
        Assignee = Clean(assignee);

        if (priorityChanged && IsOpen)
        {
            if (FirstRespondedAt is null)
                ResponseDueAt = now + TicketSlaPolicy.ResponseTarget(priority);
            ResolutionDueAt = now + TicketSlaPolicy.ResolutionTarget(priority);
        }
    }

    public void Start(DateTimeOffset now)
    {
        if (Status != TicketStatus.New)
            throw new DomainException("helpdesk.ticket.cannot_start",
                "Only a new ticket can be started.");

        Status = TicketStatus.InProgress;
        FirstRespondedAt ??= now;
    }

    public void Pend(string? reason)
    {
        if (Status != TicketStatus.InProgress)
            throw new DomainException("helpdesk.ticket.cannot_pend",
                "Only an in-progress ticket can be placed on hold.");

        var cleanReason = Clean(reason);
        if (cleanReason is null)
            throw new DomainException("helpdesk.ticket.pending_reason",
                "Enter a reason for pending the ticket.");
        if (cleanReason.Length > MaxReasonLength)
            throw new DomainException("helpdesk.ticket.pending_reason",
                $"The pending reason must be {MaxReasonLength} characters or fewer.");

        Status = TicketStatus.Pending;
        PendingReason = cleanReason;
    }

    public void Resume()
    {
        if (Status != TicketStatus.Pending)
            throw new DomainException("helpdesk.ticket.cannot_resume",
                "Only a pending ticket can be resumed.");

        Status = TicketStatus.InProgress;
        PendingReason = null;
    }

    public void Resolve(DateTimeOffset now, string? resolutionSummary)
    {
        if (Status != TicketStatus.InProgress)
            throw new DomainException("helpdesk.ticket.cannot_resolve",
                "Only an in-progress ticket can be resolved.");

        var summary = Clean(resolutionSummary);
        if (summary is null)
            throw new DomainException("helpdesk.ticket.resolution",
                "Enter a resolution summary before resolving the ticket.");
        if (summary.Length > MaxResolutionLength)
            throw new DomainException("helpdesk.ticket.resolution",
                $"The resolution summary must be {MaxResolutionLength} characters or fewer.");

        Status = TicketStatus.Resolved;
        ResolutionSummary = summary;
        ResolvedAt = now;
        FirstRespondedAt ??= now;
    }

    public void Close(DateTimeOffset now)
    {
        if (Status != TicketStatus.Resolved)
            throw new DomainException("helpdesk.ticket.cannot_close",
                "Only a resolved ticket can be closed.");

        Status = TicketStatus.Closed;
        ClosedAt = now;
    }

    public void Reopen()
    {
        if (Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            throw new DomainException("helpdesk.ticket.cannot_reopen",
                "Only a resolved or closed ticket can be reopened.");

        Status = TicketStatus.InProgress;
        ResolutionSummary = null;
        PendingReason = null;
        ResolvedAt = null;
        ClosedAt = null;
    }

    public void Cancel(DateTimeOffset now, string? reason)
    {
        if (!IsOpen)
            throw new DomainException("helpdesk.ticket.cannot_cancel",
                "Only a new, in-progress or pending ticket can be cancelled.");

        var cleanReason = Clean(reason);
        if (cleanReason is { Length: > MaxReasonLength })
            throw new DomainException("helpdesk.ticket.cancel_reason",
                $"The cancellation reason must be {MaxReasonLength} characters or fewer.");

        Status = TicketStatus.Cancelled;
        CancelledAt = now;
        CancelReason = cleanReason ?? "Cancelled by user.";
        PendingReason = null;
    }

    public bool ResponseOverdue(DateTimeOffset now) =>
        IsOpen && FirstRespondedAt is null && now > ResponseDueAt;

    public bool ResolutionOverdue(DateTimeOffset now) =>
        IsOpen && now > ResolutionDueAt;

    public string SlaState(DateTimeOffset now)
    {
        if (Status == TicketStatus.Cancelled) return "Closed";
        if (Status is TicketStatus.Resolved or TicketStatus.Closed)
            return ResolvedAt.HasValue && ResolvedAt <= ResolutionDueAt ? "Met" : "Breached";
        if (ResponseOverdue(now) || ResolutionOverdue(now)) return "Breached";
        return "On track";
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string subject,
        string description,
        string? category,
        TicketPriority priority,
        TicketChannel channel,
        string requesterName,
        string requesterEmail,
        string? assignee)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new DomainException("helpdesk.ticket.subject", "A ticket subject is required.");
        if (subject.Trim().Length > MaxSubjectLength)
            throw new DomainException("helpdesk.ticket.subject",
                $"The ticket subject must be {MaxSubjectLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("helpdesk.ticket.description", "A ticket description is required.");
        if (description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("helpdesk.ticket.description",
                $"The ticket description must be {MaxDescriptionLength} characters or fewer.");
        if (category is not null && category.Trim().Length > MaxCategoryLength)
            throw new DomainException("helpdesk.ticket.category",
                $"The category must be {MaxCategoryLength} characters or fewer.");
        if (!Enum.IsDefined(priority))
            throw new DomainException("helpdesk.ticket.priority", "Select a valid priority.");
        if (!Enum.IsDefined(channel))
            throw new DomainException("helpdesk.ticket.channel", "Select a valid channel.");
        if (string.IsNullOrWhiteSpace(requesterName))
            throw new DomainException("helpdesk.ticket.requester_name", "A requester name is required.");
        if (requesterName.Trim().Length > MaxRequesterNameLength)
            throw new DomainException("helpdesk.ticket.requester_name",
                $"The requester name must be {MaxRequesterNameLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(requesterEmail))
            throw new DomainException("helpdesk.ticket.requester_email", "A requester email is required.");
        if (requesterEmail.Trim().Length > MaxRequesterEmailLength)
            throw new DomainException("helpdesk.ticket.requester_email",
                $"The requester email must be {MaxRequesterEmailLength} characters or fewer.");
        if (!requesterEmail.Contains('@') || requesterEmail.StartsWith('@') || requesterEmail.EndsWith('@'))
            throw new DomainException("helpdesk.ticket.requester_email", "Enter a valid requester email address.");
        if (assignee is not null && assignee.Trim().Length > MaxAssigneeLength)
            throw new DomainException("helpdesk.ticket.assignee",
                $"The assignee must be {MaxAssigneeLength} characters or fewer.");
    }
}

/// <summary>
/// A knowledge base article. Articles start as Draft, are Published for agents and
/// customers, and can be Archived; archived articles must be republished before editing.
/// Codes are generated as KB-YYYY-####.
/// </summary>
public sealed class KnowledgeArticle : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxTitleLength = 160;
    public const int MaxCategoryLength = 80;
    public const int MaxSummaryLength = 400;
    public const int MaxContentLength = 4000;
    public const int MaxTagsLength = 240;
    public const int MaxAuthorLength = 120;

    public string Number { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string? Summary { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? Tags { get; set; }
    public string? Author { get; set; }
    public ArticleStatus Status { get; set; } = ArticleStatus.Draft;
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }

    public static KnowledgeArticle Create(
        string number,
        string title,
        string? category,
        string? summary,
        string content,
        string? tags,
        string? author)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("helpdesk.article.number", "An article number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("helpdesk.article.number",
                $"The article number must be {MaxNumberLength} characters or fewer.");

        Validate(title, category, summary, content, tags, author);

        return new KnowledgeArticle
        {
            Number = number.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Category = Clean(category) ?? "General",
            Summary = Clean(summary),
            Content = content.Trim(),
            Tags = Clean(tags),
            Author = Clean(author),
            Status = ArticleStatus.Draft
        };
    }

    public void Update(
        string title,
        string? category,
        string? summary,
        string content,
        string? tags,
        string? author)
    {
        if (Status == ArticleStatus.Archived)
            throw new DomainException("helpdesk.article.locked",
                "Archived articles must be republished before editing.");

        Validate(title, category, summary, content, tags, author);

        Title = title.Trim();
        Category = Clean(category) ?? "General";
        Summary = Clean(summary);
        Content = content.Trim();
        Tags = Clean(tags);
        Author = Clean(author);
    }

    public void Publish(DateTimeOffset now)
    {
        if (Status == ArticleStatus.Published)
            throw new DomainException("helpdesk.article.cannot_publish",
                "Only draft or archived articles can be published.");

        Status = ArticleStatus.Published;
        PublishedAt = now;
        ArchivedAt = null;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != ArticleStatus.Published)
            throw new DomainException("helpdesk.article.cannot_archive",
                "Only published articles can be archived.");

        Status = ArticleStatus.Archived;
        ArchivedAt = now;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string title,
        string? category,
        string? summary,
        string content,
        string? tags,
        string? author)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("helpdesk.article.title", "An article title is required.");
        if (title.Trim().Length > MaxTitleLength)
            throw new DomainException("helpdesk.article.title",
                $"The article title must be {MaxTitleLength} characters or fewer.");
        if (category is not null && category.Trim().Length > MaxCategoryLength)
            throw new DomainException("helpdesk.article.category",
                $"The category must be {MaxCategoryLength} characters or fewer.");
        if (summary is not null && summary.Trim().Length > MaxSummaryLength)
            throw new DomainException("helpdesk.article.summary",
                $"The summary must be {MaxSummaryLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("helpdesk.article.content", "Article content is required.");
        if (content.Trim().Length > MaxContentLength)
            throw new DomainException("helpdesk.article.content",
                $"The content must be {MaxContentLength} characters or fewer.");
        if (tags is not null && tags.Trim().Length > MaxTagsLength)
            throw new DomainException("helpdesk.article.tags",
                $"The tags must be {MaxTagsLength} characters or fewer.");
        if (author is not null && author.Trim().Length > MaxAuthorLength)
            throw new DomainException("helpdesk.article.author",
                $"The author must be {MaxAuthorLength} characters or fewer.");
    }
}

/// <summary>
/// Customer satisfaction feedback recorded once against a resolved or closed ticket.
/// Feedback is immutable after submission and scored from 1 (very dissatisfied) to 5 (very satisfied).
/// </summary>
public sealed class CsatResponse : AggregateRoot
{
    public const int MaxCommentLength = 600;
    public const int MaxSubmittedByLength = 120;

    public Guid TicketId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public string? SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }

    public static CsatResponse Record(
        SupportTicket ticket,
        int rating,
        string? comment,
        string? submittedBy,
        DateTimeOffset now)
    {
        if (ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            throw new DomainException("helpdesk.csat.ticket_state",
                "Feedback can only be recorded for resolved or closed tickets.");
        if (rating is < 1 or > 5)
            throw new DomainException("helpdesk.csat.rating", "Rating must be between 1 and 5.");

        var cleanComment = SupportTicket.Clean(comment);
        if (cleanComment is { Length: > MaxCommentLength })
            throw new DomainException("helpdesk.csat.comment",
                $"The comment must be {MaxCommentLength} characters or fewer.");

        var cleanSubmittedBy = SupportTicket.Clean(submittedBy);
        if (cleanSubmittedBy is { Length: > MaxSubmittedByLength })
            throw new DomainException("helpdesk.csat.submitted_by",
                $"The submitted by name must be {MaxSubmittedByLength} characters or fewer.");

        return new CsatResponse
        {
            TicketId = ticket.Id,
            Rating = rating,
            Comment = cleanComment,
            SubmittedBy = cleanSubmittedBy,
            SubmittedAt = now
        };
    }
}
