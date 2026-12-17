using Rems.Modules.Messaging.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class MessagingDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static MessageTemplate NewTemplate(
        string code = "WELCOME_EMAIL",
        string name = "Welcome email",
        MessageChannel channel = MessageChannel.Email,
        string? subject = "Welcome to {{reference}}",
        string body = "Dear {{name}}, welcome to {{reference}}.",
        string? description = "Sent when a new customer is onboarded.") =>
        MessageTemplate.Create(code, name, channel, subject, body, description);

    private static Message NewMessage(
        string number = "MSG-2026-0001",
        MessageChannel channel = MessageChannel.Email,
        string recipientName = "Neema Mushi",
        string recipientAddress = "neema.mushi@example.com",
        string? subject = "Welcome to Palm Grove Estate",
        string body = "Dear Neema, welcome.",
        Guid? templateId = null,
        string? relatedTo = "Palm Grove Estate",
        DateOnly? scheduledFor = null) =>
        Message.Create(number, channel, recipientName, recipientAddress, subject, body,
            templateId, relatedTo, scheduledFor, Now);

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    // ----- templates -------------------------------------------------------

    [Fact]
    public void Template_create_normalises_fields_and_starts_active()
    {
        var template = MessageTemplate.Create(" welcome_email ", " Welcome email ",
            MessageChannel.Email, " Welcome to {{reference}} ", " Dear {{name}} ", " Onboarding ");

        Assert.Equal("WELCOME_EMAIL", template.Code);
        Assert.Equal("Welcome email", template.Name);
        Assert.Equal(MessageChannel.Email, template.Channel);
        Assert.Equal("Welcome to {{reference}}", template.Subject);
        Assert.Equal("Dear {{name}}", template.Body);
        Assert.Equal("Onboarding", template.Description);
        Assert.True(template.IsActive);
        Assert.NotEqual(Guid.Empty, template.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("WELCOME EMAIL")]
    [InlineData("welcome!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Template_create_rejects_invalid_code(string code)
    {
        var error = Fails(() => NewTemplate(code: code));
        Assert.Equal("messaging.template.code", error.Code);
    }

    [Fact]
    public void Template_create_requires_subject_for_email()
    {
        var error = Fails(() => NewTemplate(subject: "  "));
        Assert.Equal("messaging.template.subject", error.Code);
    }

    [Fact]
    public void Template_create_allows_missing_subject_for_sms()
    {
        var template = NewTemplate(code: "PAYMENT_DUE_SMS", channel: MessageChannel.Sms,
            subject: "  ", body: "Hi {{name}}, your instalment is due.");

        Assert.Null(template.Subject);
        Assert.Equal(MessageChannel.Sms, template.Channel);
    }

    [Fact]
    public void Template_create_validates_body_name_and_description()
    {
        Assert.Equal("messaging.template.body", Fails(() => NewTemplate(body: "  ")).Code);
        Assert.Equal("messaging.template.body", Fails(() => NewTemplate(body: new string('x', 4001))).Code);
        Assert.Equal("messaging.template.name", Fails(() => NewTemplate(name: " ")).Code);
        Assert.Equal("messaging.template.name", Fails(() => NewTemplate(name: new string('x', 121))).Code);
        Assert.Equal("messaging.template.description",
            Fails(() => NewTemplate(description: new string('x', 401))).Code);
    }

    [Fact]
    public void Template_update_changes_fields_and_set_active_toggles()
    {
        var template = NewTemplate();

        template.Update("Instalment reminder", MessageChannel.Sms, null, "Hi {{name}}, payment due.", null);

        Assert.Equal("Instalment reminder", template.Name);
        Assert.Equal(MessageChannel.Sms, template.Channel);
        Assert.Null(template.Subject);
        Assert.Equal("Hi {{name}}, payment due.", template.Body);
        Assert.Null(template.Description);

        template.SetActive(false);
        Assert.False(template.IsActive);
        template.SetActive(true);
        Assert.True(template.IsActive);

        var error = Fails(() => template.Update("Broken", MessageChannel.Email, null, "Body", null));
        Assert.Equal("messaging.template.subject", error.Code);
    }

    [Fact]
    public void Renderer_replaces_placeholders_case_insensitively()
    {
        var rendered = MessageTemplateRenderer.Render(
            "Hi {{NAME}} at {{ Reference }} / {{recipient}}", "Neema Mushi", "Palm Grove Estate");

        Assert.Equal("Hi Neema Mushi at Palm Grove Estate / Neema Mushi", rendered);
    }

    [Fact]
    public void Renderer_blanks_missing_reference_and_ignores_unknown_placeholders()
    {
        Assert.Equal("Ref  {{other}}", MessageTemplateRenderer.Render("Ref {{reference}} {{other}}", "Neema", null));
        Assert.Equal(string.Empty, MessageTemplateRenderer.Render(null, "Neema", "Ref"));
    }

    // ----- messages --------------------------------------------------------

    [Fact]
    public void Message_create_queues_and_records_initial_event()
    {
        var templateId = Guid.NewGuid();
        var scheduled = new DateOnly(2026, 12, 20);

        var message = NewMessage(number: " msg-2026-0001 ", recipientName: " Neema Mushi ",
            subject: " Welcome ", body: " Dear Neema, welcome. ", templateId: templateId,
            relatedTo: " Palm Grove Estate ", scheduledFor: scheduled);

        Assert.Equal("MSG-2026-0001", message.Number);
        Assert.Equal("Neema Mushi", message.RecipientName);
        Assert.Equal("Welcome", message.Subject);
        Assert.Equal("Dear Neema, welcome.", message.Body);
        Assert.Equal(templateId, message.TemplateId);
        Assert.Equal("Palm Grove Estate", message.RelatedTo);
        Assert.Equal(scheduled, message.ScheduledFor);
        Assert.Equal(MessageStatus.Queued, message.Status);
        Assert.Null(message.SentAt);
        Assert.Null(message.FailedAt);
        Assert.Null(message.CancelledAt);

        var deliveryEvent = Assert.Single(message.Events);
        Assert.Equal(message.Id, deliveryEvent.MessageId);
        Assert.Equal(MessageStatus.Queued, deliveryEvent.Status);
        Assert.NotNull(deliveryEvent.Note);
        Assert.Equal(Now, deliveryEvent.OccurredAt);
    }

    [Fact]
    public void Message_create_clears_blank_subject_and_empty_template_id_for_sms()
    {
        var message = NewMessage(channel: MessageChannel.Sms, recipientAddress: "+255 712 345 678",
            subject: "   ", templateId: Guid.Empty);

        Assert.Null(message.Subject);
        Assert.Null(message.TemplateId);
        Assert.Equal(MessageChannel.Sms, message.Channel);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    [InlineData("a b@c.com")]
    [InlineData("")]
    public void Message_create_rejects_invalid_email_addresses(string address)
    {
        var error = Fails(() => NewMessage(recipientAddress: address));
        Assert.Equal("messaging.message.recipient_address", error.Code);
    }

    [Theory]
    [InlineData(MessageChannel.Sms, "12345")]
    [InlineData(MessageChannel.Sms, "1234567890123456")]
    [InlineData(MessageChannel.Sms, "0800-CALL-NOW")]
    [InlineData(MessageChannel.WhatsApp, "++255712345678")]
    [InlineData(MessageChannel.WhatsApp, "7123456789x")]
    public void Message_create_rejects_invalid_phone_numbers(MessageChannel channel, string address)
    {
        var error = Fails(() => NewMessage(channel: channel, recipientAddress: address, subject: null));
        Assert.Equal("messaging.message.recipient_address", error.Code);
    }

    [Theory]
    [InlineData(MessageChannel.Sms, "+255 712 345 678")]
    [InlineData(MessageChannel.Sms, "(022) 211-3344")]
    [InlineData(MessageChannel.WhatsApp, "0712345678")]
    public void Message_create_accepts_valid_phone_numbers(MessageChannel channel, string address)
    {
        var message = NewMessage(channel: channel, recipientAddress: address, subject: null);

        Assert.Equal(channel, message.Channel);
        Assert.Equal(address, message.RecipientAddress);
        Assert.Equal(MessageStatus.Queued, message.Status);
    }

    [Fact]
    public void Message_create_requires_subject_for_email()
    {
        var error = Fails(() => NewMessage(subject: "   "));
        Assert.Equal("messaging.message.subject", error.Code);
    }

    [Fact]
    public void Message_create_validates_recipient_body_and_related_reference()
    {
        Assert.Equal("messaging.message.recipient_name",
            Fails(() => NewMessage(recipientName: " ")).Code);
        Assert.Equal("messaging.message.recipient_name",
            Fails(() => NewMessage(recipientName: new string('x', 121))).Code);
        Assert.Equal("messaging.message.body", Fails(() => NewMessage(body: " ")).Code);
        Assert.Equal("messaging.message.body",
            Fails(() => NewMessage(body: new string('x', 4001))).Code);
        Assert.Equal("messaging.message.related_to",
            Fails(() => NewMessage(relatedTo: new string('x', 161))).Code);
        Assert.Equal("messaging.message.number", Fails(() => NewMessage(number: " ")).Code);
    }

    [Fact]
    public void Message_update_changes_a_queued_message()
    {
        var templateId = Guid.NewGuid();
        var scheduled = new DateOnly(2026, 12, 24);
        var message = NewMessage();

        message.Update(MessageChannel.WhatsApp, "Joseph Mwita", "+255 786 554 120", null,
            "Hello Joseph, your viewing is confirmed.", templateId, "Riverside Business Park", scheduled);

        Assert.Equal(MessageChannel.WhatsApp, message.Channel);
        Assert.Equal("Joseph Mwita", message.RecipientName);
        Assert.Equal("+255 786 554 120", message.RecipientAddress);
        Assert.Null(message.Subject);
        Assert.Equal("Hello Joseph, your viewing is confirmed.", message.Body);
        Assert.Equal(templateId, message.TemplateId);
        Assert.Equal("Riverside Business Park", message.RelatedTo);
        Assert.Equal(scheduled, message.ScheduledFor);
        Assert.Single(message.Events);
    }

    [Fact]
    public void Message_update_rejects_non_queued_message()
    {
        var message = NewMessage();
        message.MarkSent(Now);

        var error = Fails(() => message.Update(MessageChannel.Email, "Neema Mushi",
            "neema.mushi@example.com", "Welcome", "Changed body", null, null, null));
        Assert.Equal("messaging.message.locked", error.Code);
    }

    [Fact]
    public void Message_mark_sent_transitions_and_records_event()
    {
        var message = NewMessage();

        message.MarkSent(Now.AddMinutes(5));

        Assert.Equal(MessageStatus.Sent, message.Status);
        Assert.Equal(Now.AddMinutes(5), message.SentAt);
        Assert.Null(message.FailedAt);
        Assert.Null(message.FailureReason);
        Assert.Equal([MessageStatus.Queued, MessageStatus.Sent],
            message.Events.Select(e => e.Status).ToArray());
    }

    [Fact]
    public void Message_mark_sent_rejects_non_queued_message()
    {
        var message = NewMessage();
        message.MarkSent(Now);

        var error = Fails(() => message.MarkSent(Now.AddMinutes(1)));
        Assert.Equal("messaging.message.not_queued", error.Code);
    }

    [Fact]
    public void Message_mark_failed_records_reason_and_event()
    {
        var message = NewMessage();

        message.MarkFailed(Now.AddMinutes(5), "  Recipient mailbox is full.  ");

        Assert.Equal(MessageStatus.Failed, message.Status);
        Assert.Equal(Now.AddMinutes(5), message.FailedAt);
        Assert.Equal("Recipient mailbox is full.", message.FailureReason);
        var failedEvent = message.Events.Last();
        Assert.Equal(MessageStatus.Failed, failedEvent.Status);
        Assert.Equal("Recipient mailbox is full.", failedEvent.Note);
    }

    [Fact]
    public void Message_mark_failed_requires_reason()
    {
        var message = NewMessage();

        var error = Fails(() => message.MarkFailed(Now, "   "));
        Assert.Equal("messaging.message.failure_reason", error.Code);

        var sent = NewMessage();
        sent.MarkSent(Now);
        Assert.Equal("messaging.message.not_queued",
            Fails(() => sent.MarkFailed(Now, "Too late")).Code);
    }

    [Fact]
    public void Message_retry_requeues_failed_message_and_clears_failure()
    {
        var message = NewMessage();
        message.MarkFailed(Now, "Gateway timeout.");

        message.Retry(Now.AddHours(1));

        Assert.Equal(MessageStatus.Queued, message.Status);
        Assert.Null(message.FailedAt);
        Assert.Null(message.FailureReason);
        Assert.Null(message.SentAt);
        Assert.Equal([MessageStatus.Queued, MessageStatus.Failed, MessageStatus.Queued],
            message.Events.Select(e => e.Status).ToArray());
    }

    [Fact]
    public void Message_retry_then_send_clears_failure_and_records_history()
    {
        var message = NewMessage();
        message.MarkFailed(Now, "Gateway timeout.");
        message.Retry(Now.AddHours(1));

        message.MarkSent(Now.AddHours(2));

        Assert.Equal(MessageStatus.Sent, message.Status);
        Assert.Equal(Now.AddHours(2), message.SentAt);
        Assert.Null(message.FailedAt);
        Assert.Null(message.FailureReason);
        Assert.Equal([MessageStatus.Queued, MessageStatus.Failed, MessageStatus.Queued, MessageStatus.Sent],
            message.Events.Select(e => e.Status).ToArray());
    }

    [Fact]
    public void Message_retry_rejects_non_failed_message()
    {
        var message = NewMessage();

        var error = Fails(() => message.Retry(Now));
        Assert.Equal("messaging.message.not_failed", error.Code);

        var sent = NewMessage();
        sent.MarkSent(Now);
        Assert.Equal("messaging.message.not_failed", Fails(() => sent.Retry(Now)).Code);
    }

    [Theory]
    [InlineData(MessageStatus.Queued)]
    [InlineData(MessageStatus.Failed)]
    public void Message_cancel_queued_or_failed_message_records_reason(MessageStatus status)
    {
        var message = NewMessage();
        if (status == MessageStatus.Failed) message.MarkFailed(Now, "Gateway timeout.");

        var cancelledAt = Now.AddHours(3);
        message.Cancel(cancelledAt, "  Customer asked to reschedule.  ");

        Assert.Equal(MessageStatus.Cancelled, message.Status);
        Assert.Equal(cancelledAt, message.CancelledAt);
        Assert.Equal("Customer asked to reschedule.", message.CancelReason);
        var cancelledEvent = message.Events.Last();
        Assert.Equal(MessageStatus.Cancelled, cancelledEvent.Status);
        Assert.Equal("Customer asked to reschedule.", cancelledEvent.Note);
        Assert.Equal(cancelledAt, cancelledEvent.OccurredAt);
    }

    [Fact]
    public void Message_cancel_without_reason_uses_default_event_note()
    {
        var message = NewMessage();

        message.Cancel(Now, null);

        Assert.Equal(MessageStatus.Cancelled, message.Status);
        Assert.Null(message.CancelReason);
        Assert.Equal("Cancelled by user.", message.Events.Last().Note);
    }

    [Fact]
    public void Message_cancel_rejects_sent_and_cancelled_messages()
    {
        var sent = NewMessage();
        sent.MarkSent(Now);
        Assert.Equal("messaging.message.cannot_cancel", Fails(() => sent.Cancel(Now, "Too late")).Code);

        var cancelled = NewMessage();
        cancelled.Cancel(Now, "Not needed.");
        Assert.Equal("messaging.message.cannot_cancel",
            Fails(() => cancelled.Cancel(Now.AddMinutes(1), "Again")).Code);
    }
}
