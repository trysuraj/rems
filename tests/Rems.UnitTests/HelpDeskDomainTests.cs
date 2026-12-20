using Rems.Modules.HelpDesk.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class HelpDeskDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static SupportTicket NewTicket(
        string number = "TKT-2026-0001",
        string subject = "Water leakage under the kitchen sink",
        string description = "A steady drip under the sink since morning.",
        string? category = "Maintenance",
        TicketPriority priority = TicketPriority.Medium,
        TicketChannel channel = TicketChannel.Email,
        string requesterName = "Grace Kimaro",
        string requesterEmail = "grace.kimaro@example.com",
        string? assignee = "Neema Kessy",
        DateTimeOffset? now = null) =>
        SupportTicket.Create(number, subject, description, category, priority, channel,
            requesterName, requesterEmail, assignee, now ?? Now);

    private static KnowledgeArticle NewArticle(
        string number = "KB-2026-0001",
        string title = "How to report a water leak",
        string? category = "Maintenance",
        string? summary = "Steps residents should follow when they spot a leak.",
        string content = "Turn off the isolation valve, then raise a ticket with your unit number.",
        string? tags = "water, leak, maintenance",
        string? author = "Neema Kessy") =>
        KnowledgeArticle.Create(number, title, category, summary, content, tags, author);

    private static SupportTicket ResolvedTicket(DateTimeOffset? resolvedAt = null)
    {
        var ticket = NewTicket();
        ticket.Start(Now.AddMinutes(30));
        ticket.Resolve(resolvedAt ?? Now.AddHours(2), "Joint tightened and leak stopped.");
        return ticket;
    }

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    // ----- tickets ---------------------------------------------------------

    [Theory]
    [InlineData(TicketPriority.Critical, 2, 8)]
    [InlineData(TicketPriority.High, 4, 24)]
    [InlineData(TicketPriority.Medium, 8, 48)]
    [InlineData(TicketPriority.Low, 24, 72)]
    public void Ticket_sla_policy_matches_priority_targets(
        TicketPriority priority, int responseHours, int resolutionHours)
    {
        Assert.Equal(TimeSpan.FromHours(responseHours), TicketSlaPolicy.ResponseTarget(priority));
        Assert.Equal(TimeSpan.FromHours(resolutionHours), TicketSlaPolicy.ResolutionTarget(priority));
    }

    [Fact]
    public void Ticket_create_normalises_fields_and_sets_deadlines()
    {
        var ticket = NewTicket(
            number: " tkt-2026-0001 ",
            subject: " Water leakage ",
            description: " Drip under the sink. ",
            category: " ",
            assignee: " ");

        Assert.Equal("TKT-2026-0001", ticket.Number);
        Assert.Equal("Water leakage", ticket.Subject);
        Assert.Equal("Drip under the sink.", ticket.Description);
        Assert.Equal("General", ticket.Category);
        Assert.Null(ticket.Assignee);
        Assert.Equal(TicketPriority.Medium, ticket.Priority);
        Assert.Equal(TicketChannel.Email, ticket.Channel);
        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Equal(Now.AddHours(8), ticket.ResponseDueAt);
        Assert.Equal(Now.AddHours(48), ticket.ResolutionDueAt);
        Assert.Null(ticket.FirstRespondedAt);
        Assert.Null(ticket.ResolvedAt);
        Assert.Null(ticket.ClosedAt);
        Assert.NotEqual(Guid.Empty, ticket.Id);
    }

    [Fact]
    public void Ticket_create_validates_inputs()
    {
        Assert.Equal("helpdesk.ticket.number", Fails(() => NewTicket(number: " ")).Code);
        Assert.Equal("helpdesk.ticket.number",
            Fails(() => NewTicket(number: new string('x', 25))).Code);
        Assert.Equal("helpdesk.ticket.subject", Fails(() => NewTicket(subject: " ")).Code);
        Assert.Equal("helpdesk.ticket.subject",
            Fails(() => NewTicket(subject: new string('x', 161))).Code);
        Assert.Equal("helpdesk.ticket.description", Fails(() => NewTicket(description: " ")).Code);
        Assert.Equal("helpdesk.ticket.description",
            Fails(() => NewTicket(description: new string('x', 2001))).Code);
        Assert.Equal("helpdesk.ticket.category",
            Fails(() => NewTicket(category: new string('x', 81))).Code);
        Assert.Equal("helpdesk.ticket.priority",
            Fails(() => NewTicket(priority: (TicketPriority)99)).Code);
        Assert.Equal("helpdesk.ticket.channel",
            Fails(() => NewTicket(channel: (TicketChannel)99)).Code);
        Assert.Equal("helpdesk.ticket.requester_name",
            Fails(() => NewTicket(requesterName: " ")).Code);
        Assert.Equal("helpdesk.ticket.requester_name",
            Fails(() => NewTicket(requesterName: new string('x', 121))).Code);
        Assert.Equal("helpdesk.ticket.requester_email",
            Fails(() => NewTicket(requesterEmail: " ")).Code);
        Assert.Equal("helpdesk.ticket.requester_email",
            Fails(() => NewTicket(requesterEmail: "grace.kimaro")).Code);
        Assert.Equal("helpdesk.ticket.requester_email",
            Fails(() => NewTicket(requesterEmail: "@example.com")).Code);
        Assert.Equal("helpdesk.ticket.requester_email",
            Fails(() => NewTicket(requesterEmail: "grace@")).Code);
        Assert.Equal("helpdesk.ticket.requester_email",
            Fails(() => NewTicket(requesterEmail: new string('x', 161) + "@a.com")).Code);
        Assert.Equal("helpdesk.ticket.assignee",
            Fails(() => NewTicket(assignee: new string('x', 121))).Code);
    }

    [Fact]
    public void Ticket_start_moves_new_to_in_progress_and_records_first_response()
    {
        var ticket = NewTicket();

        ticket.Start(Now.AddMinutes(20));

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(Now.AddMinutes(20), ticket.FirstRespondedAt);
        Assert.Equal("helpdesk.ticket.cannot_start",
            Fails(() => ticket.Start(Now.AddHours(1))).Code);
    }

    [Fact]
    public void Ticket_pend_requires_reason_and_resume_clears_it()
    {
        var ticket = NewTicket();
        Assert.Equal("helpdesk.ticket.cannot_pend", Fails(() => ticket.Pend("Waiting")).Code);

        ticket.Start(Now.AddMinutes(10));
        Assert.Equal("helpdesk.ticket.pending_reason", Fails(() => ticket.Pend(" ")).Code);
        Assert.Equal("helpdesk.ticket.pending_reason",
            Fails(() => ticket.Pend(new string('x', 301))).Code);

        ticket.Pend(" Waiting for a spare part. ");
        Assert.Equal(TicketStatus.Pending, ticket.Status);
        Assert.Equal("Waiting for a spare part.", ticket.PendingReason);

        ticket.Resume();
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Null(ticket.PendingReason);

        Assert.Equal("helpdesk.ticket.cannot_resume", Fails(() => ticket.Resume()).Code);
    }

    [Fact]
    public void Ticket_resolve_requires_summary_from_in_progress()
    {
        var ticket = NewTicket();
        Assert.Equal("helpdesk.ticket.cannot_resolve",
            Fails(() => ticket.Resolve(Now, "Fixed.")).Code);

        ticket.Start(Now.AddMinutes(20));
        Assert.Equal("helpdesk.ticket.resolution", Fails(() => ticket.Resolve(Now, " ")).Code);
        Assert.Equal("helpdesk.ticket.resolution",
            Fails(() => ticket.Resolve(Now, new string('x', 1001))).Code);

        ticket.Resolve(Now.AddHours(2), " Joint tightened and leak stopped. ");
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(Now.AddHours(2), ticket.ResolvedAt);
        Assert.Equal("Joint tightened and leak stopped.", ticket.ResolutionSummary);
        Assert.Equal("helpdesk.ticket.cannot_resolve",
            Fails(() => ticket.Resolve(Now.AddHours(3), "Again.")).Code);
    }

    [Fact]
    public void Ticket_close_only_from_resolved()
    {
        var ticket = NewTicket();
        Assert.Equal("helpdesk.ticket.cannot_close", Fails(() => ticket.Close(Now)).Code);

        ticket.Start(Now.AddMinutes(20));
        Assert.Equal("helpdesk.ticket.cannot_close", Fails(() => ticket.Close(Now)).Code);

        ticket.Resolve(Now.AddHours(2), "Fixed.");
        ticket.Close(Now.AddHours(5));
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(Now.AddHours(5), ticket.ClosedAt);
        Assert.Equal("helpdesk.ticket.cannot_close",
            Fails(() => ticket.Close(Now.AddHours(6))).Code);
    }

    [Fact]
    public void Ticket_reopen_returns_resolved_or_closed_to_in_progress_and_clears_resolution()
    {
        var resolved = ResolvedTicket();
        resolved.Reopen();
        Assert.Equal(TicketStatus.InProgress, resolved.Status);
        Assert.Null(resolved.ResolutionSummary);
        Assert.Null(resolved.ResolvedAt);
        Assert.Null(resolved.ClosedAt);

        var closed = ResolvedTicket();
        closed.Close(Now.AddHours(5));
        closed.Reopen();
        Assert.Equal(TicketStatus.InProgress, closed.Status);
        Assert.Null(closed.ResolutionSummary);
        Assert.Null(closed.ResolvedAt);
        Assert.Null(closed.ClosedAt);
        Assert.Equal(Now.AddMinutes(30), closed.FirstRespondedAt);

        Assert.Equal("helpdesk.ticket.cannot_reopen", Fails(() => NewTicket().Reopen()).Code);

        var cancelled = NewTicket();
        cancelled.Cancel(Now, "Duplicate.");
        Assert.Equal("helpdesk.ticket.cannot_reopen", Fails(() => cancelled.Reopen()).Code);
    }

    [Fact]
    public void Ticket_cancel_from_open_states_uses_default_reason_and_locks_ticket()
    {
        var newTicket = NewTicket();
        newTicket.Cancel(Now, null);
        Assert.Equal(TicketStatus.Cancelled, newTicket.Status);
        Assert.Equal(Now, newTicket.CancelledAt);
        Assert.Equal("Cancelled by user.", newTicket.CancelReason);

        var inProgress = NewTicket();
        inProgress.Start(Now.AddMinutes(10));
        inProgress.Cancel(Now.AddHours(1), " Duplicate request. ");
        Assert.Equal("Duplicate request.", inProgress.CancelReason);

        var pending = NewTicket();
        pending.Start(Now.AddMinutes(10));
        pending.Pend("Waiting for parts.");
        pending.Cancel(Now.AddHours(1), "No longer required.");
        Assert.Equal(TicketStatus.Cancelled, pending.Status);
        Assert.Null(pending.PendingReason);

        Assert.Equal("helpdesk.ticket.cannot_cancel",
            Fails(() => newTicket.Cancel(Now, "Again")).Code);
        Assert.Equal("helpdesk.ticket.cannot_cancel",
            Fails(() => ResolvedTicket().Cancel(Now, "Too late")).Code);
        Assert.Equal("helpdesk.ticket.cancel_reason",
            Fails(() => NewTicket().Cancel(Now, new string('x', 301))).Code);

        Assert.Equal("helpdesk.ticket.locked",
            Fails(() => newTicket.Update("Subject", "Description", "Category",
                TicketPriority.Low, TicketChannel.Email, "Name", "name@example.com", null, Now)).Code);
    }

    [Fact]
    public void Ticket_update_edits_fields_and_recalculates_open_deadlines_on_priority_change()
    {
        var ticket = NewTicket();
        ticket.Update(" Updated subject ", " Updated description ", " ",
            TicketPriority.High, TicketChannel.Phone, " Peter Mwita ",
            " peter.mwita@example.com ", " Baraka Mwita ", Now.AddHours(2));

        Assert.Equal("Updated subject", ticket.Subject);
        Assert.Equal("Updated description", ticket.Description);
        Assert.Equal("General", ticket.Category);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(TicketChannel.Phone, ticket.Channel);
        Assert.Equal("Peter Mwita", ticket.RequesterName);
        Assert.Equal("peter.mwita@example.com", ticket.RequesterEmail);
        Assert.Equal("Baraka Mwita", ticket.Assignee);
        Assert.Equal(Now.AddHours(2).AddHours(4), ticket.ResponseDueAt);
        Assert.Equal(Now.AddHours(2).AddHours(24), ticket.ResolutionDueAt);

        ticket.Update("Updated subject", "Updated description", "Maintenance",
            TicketPriority.High, TicketChannel.Phone, "Peter Mwita",
            "peter.mwita@example.com", null, Now.AddHours(6));
        Assert.Equal(Now.AddHours(2).AddHours(4), ticket.ResponseDueAt);
        Assert.Equal(Now.AddHours(2).AddHours(24), ticket.ResolutionDueAt);
    }

    [Fact]
    public void Ticket_update_preserves_response_deadline_after_first_response()
    {
        var ticket = NewTicket();
        ticket.Start(Now.AddHours(1));
        var originalResponseDue = ticket.ResponseDueAt;

        ticket.Update("Updated subject", "Updated description", "Maintenance",
            TicketPriority.Critical, TicketChannel.Email, "Grace Kimaro",
            "grace.kimaro@example.com", "Neema Kessy", Now.AddHours(3));

        Assert.Equal(originalResponseDue, ticket.ResponseDueAt);
        Assert.Equal(Now.AddHours(1), ticket.FirstRespondedAt);
        Assert.Equal(Now.AddHours(3).AddHours(8), ticket.ResolutionDueAt);
    }

    [Fact]
    public void Ticket_update_on_resolved_ticket_does_not_recalculate_deadlines()
    {
        var ticket = ResolvedTicket(Now.AddHours(2));
        var responseDue = ticket.ResponseDueAt;
        var resolutionDue = ticket.ResolutionDueAt;

        ticket.Update("Updated subject", "Updated description", "Maintenance",
            TicketPriority.Low, TicketChannel.Email, "Grace Kimaro",
            "grace.kimaro@example.com", "Neema Kessy", Now.AddHours(10));

        Assert.Equal(TicketPriority.Low, ticket.Priority);
        Assert.Equal(responseDue, ticket.ResponseDueAt);
        Assert.Equal(resolutionDue, ticket.ResolutionDueAt);
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
    }

    [Fact]
    public void Ticket_sla_state_is_on_track_until_response_overdue()
    {
        var ticket = NewTicket();

        Assert.Equal("On track", ticket.SlaState(Now.AddHours(7)));
        Assert.Equal("On track", ticket.SlaState(Now.AddHours(8)));
        Assert.Equal("Breached", ticket.SlaState(Now.AddHours(8).AddMinutes(1)));
        Assert.True(ticket.ResponseOverdue(Now.AddHours(8).AddMinutes(1)));

        ticket.Start(Now.AddHours(2));
        Assert.False(ticket.ResponseOverdue(Now.AddHours(9)));
        Assert.Equal("On track", ticket.SlaState(Now.AddHours(47)));
    }

    [Fact]
    public void Ticket_sla_state_resolution_overdue_breaches_even_after_first_response()
    {
        var ticket = NewTicket();
        ticket.Start(Now.AddHours(1));

        Assert.False(ticket.ResolutionOverdue(Now.AddHours(48)));
        Assert.Equal("On track", ticket.SlaState(Now.AddHours(48)));
        Assert.True(ticket.ResolutionOverdue(Now.AddHours(48).AddMinutes(1)));
        Assert.Equal("Breached", ticket.SlaState(Now.AddHours(48).AddMinutes(1)));
    }

    [Fact]
    public void Ticket_sla_state_for_resolved_and_closed_reflects_resolution_deadline()
    {
        var met = ResolvedTicket(Now.AddHours(48));
        Assert.Equal("Met", met.SlaState(Now.AddDays(5)));
        met.Close(Now.AddDays(4));
        Assert.Equal("Met", met.SlaState(Now.AddDays(5)));

        var breached = ResolvedTicket(Now.AddHours(48).AddMinutes(1));
        Assert.Equal("Breached", breached.SlaState(Now.AddDays(5)));
        breached.Close(Now.AddDays(4));
        Assert.Equal("Breached", breached.SlaState(Now.AddDays(5)));
    }

    [Fact]
    public void Ticket_sla_state_for_cancelled_is_closed()
    {
        var ticket = NewTicket();
        ticket.Cancel(Now.AddHours(1), "Duplicate.");

        Assert.Equal("Closed", ticket.SlaState(Now.AddDays(10)));
        Assert.False(ticket.ResponseOverdue(Now.AddDays(10)));
        Assert.False(ticket.ResolutionOverdue(Now.AddDays(10)));
    }

    // ----- knowledge base ------------------------------------------------

    [Fact]
    public void Article_create_normalises_fields_and_starts_draft()
    {
        var article = NewArticle(
            number: " kb-2026-0001 ",
            title: " How to report a water leak ",
            category: " ",
            summary: " ",
            content: " Turn off the valve first. ",
            tags: " ",
            author: " ");

        Assert.Equal("KB-2026-0001", article.Number);
        Assert.Equal("How to report a water leak", article.Title);
        Assert.Equal("General", article.Category);
        Assert.Null(article.Summary);
        Assert.Equal("Turn off the valve first.", article.Content);
        Assert.Null(article.Tags);
        Assert.Null(article.Author);
        Assert.Equal(ArticleStatus.Draft, article.Status);
        Assert.Null(article.PublishedAt);
        Assert.Null(article.ArchivedAt);
        Assert.NotEqual(Guid.Empty, article.Id);
    }

    [Fact]
    public void Article_create_validates_inputs()
    {
        Assert.Equal("helpdesk.article.number", Fails(() => NewArticle(number: " ")).Code);
        Assert.Equal("helpdesk.article.number",
            Fails(() => NewArticle(number: new string('x', 25))).Code);
        Assert.Equal("helpdesk.article.title", Fails(() => NewArticle(title: " ")).Code);
        Assert.Equal("helpdesk.article.title",
            Fails(() => NewArticle(title: new string('x', 161))).Code);
        Assert.Equal("helpdesk.article.category",
            Fails(() => NewArticle(category: new string('x', 81))).Code);
        Assert.Equal("helpdesk.article.summary",
            Fails(() => NewArticle(summary: new string('x', 401))).Code);
        Assert.Equal("helpdesk.article.content", Fails(() => NewArticle(content: " ")).Code);
        Assert.Equal("helpdesk.article.content",
            Fails(() => NewArticle(content: new string('x', 4001))).Code);
        Assert.Equal("helpdesk.article.tags",
            Fails(() => NewArticle(tags: new string('x', 241))).Code);
        Assert.Equal("helpdesk.article.author",
            Fails(() => NewArticle(author: new string('x', 121))).Code);
    }

    [Fact]
    public void Article_publish_and_archive_lifecycle()
    {
        var article = NewArticle();
        Assert.Equal("helpdesk.article.cannot_archive",
            Fails(() => article.Archive(Now)).Code);

        article.Publish(Now);
        Assert.Equal(ArticleStatus.Published, article.Status);
        Assert.Equal(Now, article.PublishedAt);
        Assert.Null(article.ArchivedAt);
        Assert.Equal("helpdesk.article.cannot_publish",
            Fails(() => article.Publish(Now.AddHours(1))).Code);

        article.Archive(Now.AddDays(3));
        Assert.Equal(ArticleStatus.Archived, article.Status);
        Assert.Equal(Now.AddDays(3), article.ArchivedAt);
        Assert.Equal("helpdesk.article.cannot_archive",
            Fails(() => article.Archive(Now.AddDays(4))).Code);

        var republishedAt = Now.AddDays(5);
        article.Publish(republishedAt);
        Assert.Equal(ArticleStatus.Published, article.Status);
        Assert.Equal(republishedAt, article.PublishedAt);
        Assert.Null(article.ArchivedAt);
    }

    [Fact]
    public void Article_update_edits_draft_and_published_but_locks_archived()
    {
        var article = NewArticle();
        article.Update(" Updated title ", " Billing ", null,
            " Updated content. ", " billing, guide ", " Baraka Mwita ");

        Assert.Equal("Updated title", article.Title);
        Assert.Equal("Billing", article.Category);
        Assert.Null(article.Summary);
        Assert.Equal("Updated content.", article.Content);
        Assert.Equal("billing, guide", article.Tags);
        Assert.Equal("Baraka Mwita", article.Author);

        article.Publish(Now);
        article.Update("Published update", "General", "Summary",
            "Content after publishing.", null, "Neema Kessy");
        Assert.Equal("Published update", article.Title);
        Assert.Equal(ArticleStatus.Published, article.Status);

        article.Archive(Now.AddDays(1));
        var error = Fails(() => article.Update("Blocked", "General", null,
            "Should fail.", null, null));
        Assert.Equal("helpdesk.article.locked", error.Code);
        Assert.Equal("Archived articles must be republished before editing.", error.Message);
    }

    [Fact]
    public void Article_update_validates_inputs()
    {
        var article = NewArticle();
        Assert.Equal("helpdesk.article.title",
            Fails(() => article.Update(" ", null, null, "Content", null, null)).Code);
        Assert.Equal("helpdesk.article.content",
            Fails(() => article.Update("Title", null, null, " ", null, null)).Code);
        Assert.Equal("helpdesk.article.summary",
            Fails(() => article.Update("Title", null, new string('x', 401), "Content", null, null)).Code);
        Assert.Equal("helpdesk.article.tags",
            Fails(() => article.Update("Title", null, null, "Content", new string('x', 241), null)).Code);
    }

    // ----- customer satisfaction -----------------------------------------

    [Fact]
    public void Csat_record_requires_resolved_or_closed_ticket()
    {
        var newTicket = NewTicket();
        var error = Fails(() => CsatResponse.Record(newTicket, 5, "Great", "Grace Kimaro", Now));
        Assert.Equal("helpdesk.csat.ticket_state", error.Code);
        Assert.Equal("Feedback can only be recorded for resolved or closed tickets.", error.Message);

        var inProgress = NewTicket();
        inProgress.Start(Now.AddMinutes(10));
        Assert.Equal("helpdesk.csat.ticket_state",
            Fails(() => CsatResponse.Record(inProgress, 5, null, null, Now)).Code);

        var pending = NewTicket();
        pending.Start(Now.AddMinutes(10));
        pending.Pend("Waiting for parts.");
        Assert.Equal("helpdesk.csat.ticket_state",
            Fails(() => CsatResponse.Record(pending, 5, null, null, Now)).Code);

        var resolved = ResolvedTicket();
        var response = CsatResponse.Record(resolved, 5, " Quick fix. ", " Grace Kimaro ", Now.AddHours(5));
        Assert.Equal(resolved.Id, response.TicketId);
        Assert.Equal(5, response.Rating);
        Assert.Equal("Quick fix.", response.Comment);
        Assert.Equal("Grace Kimaro", response.SubmittedBy);
        Assert.Equal(Now.AddHours(5), response.SubmittedAt);

        var closed = ResolvedTicket();
        closed.Close(Now.AddHours(4));
        var closedResponse = CsatResponse.Record(closed, 1, null, null, Now.AddHours(6));
        Assert.Equal(1, closedResponse.Rating);
        Assert.Null(closedResponse.Comment);
        Assert.Null(closedResponse.SubmittedBy);
    }

    [Fact]
    public void Csat_record_validates_rating_and_length_limits()
    {
        var ticket = ResolvedTicket();

        Assert.Equal("helpdesk.csat.rating",
            Fails(() => CsatResponse.Record(ticket, 0, null, null, Now)).Code);
        Assert.Equal("helpdesk.csat.rating",
            Fails(() => CsatResponse.Record(ticket, 6, null, null, Now)).Code);
        Assert.Equal("helpdesk.csat.comment",
            Fails(() => CsatResponse.Record(ticket, 4, new string('x', 601), null, Now)).Code);
        Assert.Equal("helpdesk.csat.submitted_by",
            Fails(() => CsatResponse.Record(ticket, 4, null, new string('x', 121), Now)).Code);

        var blank = CsatResponse.Record(ticket, 3, " ", " ", Now);
        Assert.Null(blank.Comment);
        Assert.Null(blank.SubmittedBy);

        var max = CsatResponse.Record(ticket, 5, new string('x', 600), new string('y', 120), Now);
        Assert.Equal(600, max.Comment!.Length);
        Assert.Equal(120, max.SubmittedBy!.Length);
    }
}
