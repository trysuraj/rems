using Rems.Modules.Marketing.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class MarketingDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static readonly Guid AudienceId = Guid.NewGuid();

    private static MarketingAudience NewAudience(
        string code = "AUD-0001",
        string name = "Active homebuyers",
        AudienceSegment segment = AudienceSegment.Customers,
        string? description = "Verified customers with an active payment plan.",
        int estimatedSize = 1240) =>
        MarketingAudience.Create(code, name, segment, description, estimatedSize);

    private static Campaign NewCampaign(
        string number = "CMP-2026-0001",
        string name = "Palm Grove launch open day",
        CampaignChannel channel = CampaignChannel.Event,
        CampaignObjective objective = CampaignObjective.LeadGeneration,
        Guid? audienceId = null,
        string? owner = "Zawadi Mwakyusa",
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        decimal budget = 18_000_000m,
        string? description = "Two-day launch event with guided site tours.",
        string? notes = "Partnered with two mortgage providers.") =>
        Campaign.Create(number, name, channel, objective, audienceId ?? AudienceId, owner,
            startDate ?? new DateOnly(2026, 2, 10),
            endDate ?? new DateOnly(2026, 2, 12),
            budget, description, notes);

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    // ----- audiences -------------------------------------------------------

    [Fact]
    public void Audience_create_normalises_fields_and_starts_active()
    {
        var audience = MarketingAudience.Create(" aud-0001 ", " Active homebuyers ",
            AudienceSegment.Customers, " Verified customers. ", 1240);

        Assert.Equal("AUD-0001", audience.Code);
        Assert.Equal("Active homebuyers", audience.Name);
        Assert.Equal(AudienceSegment.Customers, audience.Segment);
        Assert.Equal("Verified customers.", audience.Description);
        Assert.Equal(1240, audience.EstimatedSize);
        Assert.True(audience.IsActive);
        Assert.NotEqual(Guid.Empty, audience.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AUD 0001")]
    [InlineData("audience!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAA")]
    public void Audience_create_rejects_invalid_code(string code)
    {
        var error = Fails(() => NewAudience(code: code));
        Assert.Equal("marketing.audience.code", error.Code);
    }

    [Fact]
    public void Audience_create_validates_name_description_size_and_segment()
    {
        Assert.Equal("marketing.audience.name", Fails(() => NewAudience(name: " ")).Code);
        Assert.Equal("marketing.audience.name",
            Fails(() => NewAudience(name: new string('x', 121))).Code);
        Assert.Equal("marketing.audience.description",
            Fails(() => NewAudience(description: new string('x', 401))).Code);
        Assert.Equal("marketing.audience.size", Fails(() => NewAudience(estimatedSize: -1)).Code);
        Assert.Equal("marketing.audience.segment",
            Fails(() => NewAudience(segment: (AudienceSegment)99)).Code);
    }

    [Fact]
    public void Audience_update_changes_fields_and_active_can_be_toggled()
    {
        var audience = NewAudience();

        audience.Update("Qualified investors", AudienceSegment.Investors, "  ", 180);

        Assert.Equal("Qualified investors", audience.Name);
        Assert.Equal(AudienceSegment.Investors, audience.Segment);
        Assert.Null(audience.Description);
        Assert.Equal(180, audience.EstimatedSize);
        Assert.True(audience.IsActive);

        audience.SetActive(false);
        Assert.False(audience.IsActive);

        audience.SetActive(true);
        Assert.True(audience.IsActive);
    }

    [Fact]
    public void Audience_update_validates_fields()
    {
        var audience = NewAudience();

        Assert.Equal("marketing.audience.name",
            Fails(() => audience.Update(" ", AudienceSegment.Customers, null, 10)).Code);
        Assert.Equal("marketing.audience.size",
            Fails(() => audience.Update("Name", AudienceSegment.Customers, null, -5)).Code);
        Assert.Equal("marketing.audience.description",
            Fails(() => audience.Update("Name", AudienceSegment.Customers, new string('x', 401), 10)).Code);
    }

    // ----- campaigns: creation --------------------------------------------

    [Fact]
    public void Campaign_create_normalises_fields_and_starts_as_draft()
    {
        var campaign = Campaign.Create(" cmp-2026-0001 ", " Palm Grove launch ",
            CampaignChannel.Event, CampaignObjective.LeadGeneration, AudienceId,
            " Zawadi Mwakyusa ", new DateOnly(2026, 2, 10), new DateOnly(2026, 2, 12),
            18_000_000m, " Launch event. ", " Bring banners. ");

        Assert.Equal("CMP-2026-0001", campaign.Number);
        Assert.Equal("Palm Grove launch", campaign.Name);
        Assert.Equal(CampaignChannel.Event, campaign.Channel);
        Assert.Equal(CampaignObjective.LeadGeneration, campaign.Objective);
        Assert.Equal(AudienceId, campaign.AudienceId);
        Assert.Equal("Zawadi Mwakyusa", campaign.Owner);
        Assert.Equal(new DateOnly(2026, 2, 10), campaign.StartDate);
        Assert.Equal(new DateOnly(2026, 2, 12), campaign.EndDate);
        Assert.Equal(18_000_000m, campaign.Budget);
        Assert.Equal("Launch event.", campaign.Description);
        Assert.Equal("Bring banners.", campaign.Notes);
        Assert.Equal(CampaignStatus.Draft, campaign.Status);
        Assert.Equal(0m, campaign.ActualSpend);
        Assert.Equal(0, campaign.LeadsGenerated);
        Assert.Equal(0, campaign.Conversions);
        Assert.Equal(0m, campaign.AttributedRevenue);
    }

    [Fact]
    public void Campaign_create_treats_empty_audience_as_none()
    {
        var campaign = NewCampaign(audienceId: Guid.Empty);
        Assert.Null(campaign.AudienceId);

        var withoutAudience = Campaign.Create("CMP-2026-0002", "Legacy SMS blast",
            CampaignChannel.Sms, CampaignObjective.Awareness, null, null,
            new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 25), 1_500_000m, null, null);

        Assert.Null(withoutAudience.AudienceId);
        Assert.Null(withoutAudience.Owner);
        Assert.Null(withoutAudience.Description);
        Assert.Null(withoutAudience.Notes);
    }

    [Fact]
    public void Campaign_create_validates_number_name_and_owner()
    {
        Assert.Equal("marketing.campaign.number", Fails(() => NewCampaign(number: " ")).Code);
        Assert.Equal("marketing.campaign.name", Fails(() => NewCampaign(name: " ")).Code);
        Assert.Equal("marketing.campaign.name",
            Fails(() => NewCampaign(name: new string('x', 141))).Code);
        Assert.Equal("marketing.campaign.owner",
            Fails(() => NewCampaign(owner: new string('x', 121))).Code);
    }

    [Fact]
    public void Campaign_create_validates_channel_objective_dates_budget_and_text()
    {
        Assert.Equal("marketing.campaign.channel",
            Fails(() => NewCampaign(channel: (CampaignChannel)99)).Code);
        Assert.Equal("marketing.campaign.objective",
            Fails(() => NewCampaign(objective: (CampaignObjective)99)).Code);
        Assert.Equal("marketing.campaign.dates",
            Fails(() => NewCampaign(startDate: default(DateOnly))).Code);
        Assert.Equal("marketing.campaign.dates",
            Fails(() => NewCampaign(endDate: default(DateOnly))).Code);
        Assert.Equal("marketing.campaign.dates",
            Fails(() => NewCampaign(startDate: new DateOnly(2026, 3, 5),
                endDate: new DateOnly(2026, 3, 4))).Code);
        Assert.Equal("marketing.campaign.budget", Fails(() => NewCampaign(budget: -1)).Code);
        Assert.Equal("marketing.campaign.description",
            Fails(() => NewCampaign(description: new string('x', 601))).Code);
        Assert.Equal("marketing.campaign.notes",
            Fails(() => NewCampaign(notes: new string('x', 601))).Code);
    }

    [Fact]
    public void Campaign_allows_same_day_start_and_end()
    {
        var date = new DateOnly(2026, 5, 12);
        var campaign = NewCampaign(startDate: date, endDate: date);
        Assert.Equal(date, campaign.StartDate);
        Assert.Equal(date, campaign.EndDate);
    }

    // ----- campaigns: edit and lifecycle ----------------------------------

    [Fact]
    public void Campaign_update_changes_fields_while_draft_or_scheduled()
    {
        var campaign = NewCampaign();

        campaign.Update("Palm Grove phase two", CampaignChannel.Social, CampaignObjective.Launch,
            null, "Rehema Salum", new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 31),
            14_000_000m, " Multi-platform launch. ", " Agency brief approved. ");

        Assert.Equal("Palm Grove phase two", campaign.Name);
        Assert.Equal(CampaignChannel.Social, campaign.Channel);
        Assert.Equal(CampaignObjective.Launch, campaign.Objective);
        Assert.Null(campaign.AudienceId);
        Assert.Equal("Rehema Salum", campaign.Owner);
        Assert.Equal(new DateOnly(2026, 9, 1), campaign.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), campaign.EndDate);
        Assert.Equal(14_000_000m, campaign.Budget);
        Assert.Equal("Multi-platform launch.", campaign.Description);
        Assert.Equal("Agency brief approved.", campaign.Notes);

        campaign.Schedule(Now);
        campaign.Update("Palm Grove phase two revised", CampaignChannel.Event, CampaignObjective.Launch,
            AudienceId, "Zawadi Mwakyusa", campaign.StartDate, campaign.EndDate,
            15_000_000m, null, null);
        Assert.Equal("Palm Grove phase two revised", campaign.Name);
        Assert.Equal(15_000_000m, campaign.Budget);
    }

    [Fact]
    public void Campaign_update_is_locked_outside_draft_and_scheduled()
    {
        void AssertLocked(Campaign campaign)
        {
            var error = Fails(() => campaign.Update("Changed", CampaignChannel.Email,
                CampaignObjective.Nurture, null, null, campaign.StartDate, campaign.EndDate,
                100m, null, null));
            Assert.Equal("marketing.campaign.locked", error.Code);
        }

        var active = NewCampaign();
        active.Start(Now);
        AssertLocked(active);

        var completed = NewCampaign();
        completed.Start(Now);
        completed.Complete(Now.AddDays(2));
        AssertLocked(completed);

        var cancelled = NewCampaign();
        cancelled.Cancel(Now, null);
        AssertLocked(cancelled);
    }

    [Fact]
    public void Campaign_schedule_moves_draft_to_scheduled()
    {
        var campaign = NewCampaign();
        campaign.Schedule(Now);

        Assert.Equal(CampaignStatus.Scheduled, campaign.Status);
        Assert.Equal(Now, campaign.ScheduledAt);

        Assert.Equal("marketing.campaign.cannot_schedule",
            Fails(() => campaign.Schedule(Now.AddHours(1))).Code);
    }

    [Fact]
    public void Campaign_start_can_run_from_draft_or_scheduled()
    {
        var draft = NewCampaign();
        draft.Start(Now);
        Assert.Equal(CampaignStatus.Active, draft.Status);
        Assert.Equal(Now, draft.StartedAt);

        var scheduled = NewCampaign();
        scheduled.Schedule(Now);
        scheduled.Start(Now.AddDays(1));
        Assert.Equal(CampaignStatus.Active, scheduled.Status);
        Assert.Equal(Now.AddDays(1), scheduled.StartedAt);

        Assert.Equal("marketing.campaign.cannot_start",
            Fails(() => scheduled.Start(Now.AddDays(2))).Code);
    }

    [Fact]
    public void Campaign_complete_requires_active_and_completed_campaign_is_locked()
    {
        var draft = NewCampaign();
        Assert.Equal("marketing.campaign.not_active", Fails(() => draft.Complete(Now)).Code);

        var scheduled = NewCampaign();
        scheduled.Schedule(Now);
        Assert.Equal("marketing.campaign.not_active", Fails(() => scheduled.Complete(Now)).Code);

        var active = NewCampaign();
        active.Start(Now);
        active.Complete(Now.AddDays(2));
        Assert.Equal(CampaignStatus.Completed, active.Status);
        Assert.Equal(Now.AddDays(2), active.CompletedAt);
        Assert.Equal("marketing.campaign.not_active",
            Fails(() => active.Complete(Now.AddDays(3))).Code);
        Assert.Equal("marketing.campaign.cannot_start",
            Fails(() => active.Start(Now.AddDays(3))).Code);
    }

    [Fact]
    public void Campaign_cancel_moves_open_campaigns_to_cancelled_with_reason()
    {
        var draft = NewCampaign();
        draft.Cancel(Now, "  ");
        Assert.Equal(CampaignStatus.Cancelled, draft.Status);
        Assert.Equal(Now, draft.CancelledAt);
        Assert.Equal("Cancelled by user.", draft.CancelReason);

        var scheduled = NewCampaign();
        scheduled.Schedule(Now);
        scheduled.Cancel(Now.AddDays(1), " No consent records. ");
        Assert.Equal(CampaignStatus.Cancelled, scheduled.Status);
        Assert.Equal("No consent records.", scheduled.CancelReason);

        var active = NewCampaign();
        active.Start(Now);
        active.Cancel(Now.AddDays(1), "Budget withdrawn.");
        Assert.Equal(CampaignStatus.Cancelled, active.Status);
        Assert.Equal("Budget withdrawn.", active.CancelReason);
    }

    [Fact]
    public void Campaign_cancel_rejects_completed_and_cancelled_and_long_reason()
    {
        var completed = NewCampaign();
        completed.Start(Now);
        completed.Complete(Now.AddDays(2));
        Assert.Equal("marketing.campaign.cannot_cancel", Fails(() => completed.Cancel(Now, null)).Code);

        var cancelled = NewCampaign();
        cancelled.Cancel(Now, null);
        Assert.Equal("marketing.campaign.cannot_cancel", Fails(() => cancelled.Cancel(Now, null)).Code);

        var draft = NewCampaign();
        Assert.Equal("marketing.campaign.cancel_reason",
            Fails(() => draft.Cancel(Now, new string('x', 301))).Code);
    }

    // ----- campaigns: results ---------------------------------------------

    [Fact]
    public void Campaign_record_results_updates_metrics_for_active_and_completed()
    {
        var active = NewCampaign();
        active.Start(Now);
        active.RecordResults(128, 11, 42_000_000m, 8_400_000m);

        Assert.Equal(128, active.LeadsGenerated);
        Assert.Equal(11, active.Conversions);
        Assert.Equal(42_000_000m, active.AttributedRevenue);
        Assert.Equal(8_400_000m, active.ActualSpend);

        active.Complete(Now.AddDays(2));
        active.RecordResults(130, 12, 46_000_000m, 8_600_000m);
        Assert.Equal(130, active.LeadsGenerated);
        Assert.Equal(12, active.Conversions);
        Assert.Equal(46_000_000m, active.AttributedRevenue);
        Assert.Equal(8_600_000m, active.ActualSpend);
    }

    [Fact]
    public void Campaign_record_results_is_locked_for_draft_scheduled_and_cancelled()
    {
        var draft = NewCampaign();
        Assert.Equal("marketing.campaign.results_locked",
            Fails(() => draft.RecordResults(10, 1, 100m, 50m)).Code);

        var scheduled = NewCampaign();
        scheduled.Schedule(Now);
        Assert.Equal("marketing.campaign.results_locked",
            Fails(() => scheduled.RecordResults(10, 1, 100m, 50m)).Code);

        var cancelled = NewCampaign();
        cancelled.Cancel(Now, null);
        Assert.Equal("marketing.campaign.results_locked",
            Fails(() => cancelled.RecordResults(10, 1, 100m, 50m)).Code);
    }

    [Fact]
    public void Campaign_record_results_validates_counts_revenue_and_spend()
    {
        var active = NewCampaign();
        active.Start(Now);

        Assert.Equal("marketing.campaign.leads", Fails(() => active.RecordResults(-1, 0, 0m, 0m)).Code);
        Assert.Equal("marketing.campaign.conversions",
            Fails(() => active.RecordResults(5, -1, 0m, 0m)).Code);
        Assert.Equal("marketing.campaign.conversions",
            Fails(() => active.RecordResults(5, 6, 0m, 0m)).Code);
        Assert.Equal("marketing.campaign.revenue",
            Fails(() => active.RecordResults(5, 1, -1m, 0m)).Code);
        Assert.Equal("marketing.campaign.spend",
            Fails(() => active.RecordResults(5, 1, 0m, -1m)).Code);

        Assert.Equal(0, active.LeadsGenerated);
        Assert.Equal(0m, active.AttributedRevenue);
    }
}
