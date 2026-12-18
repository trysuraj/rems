using System.Text.RegularExpressions;
using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Marketing.Domain;

public enum CampaignChannel { Email, Sms, WhatsApp, Social, Event, Referral }

public enum CampaignObjective { Awareness, LeadGeneration, Nurture, Retention, Launch }

public enum CampaignStatus { Draft, Scheduled, Active, Completed, Cancelled }

public enum AudienceSegment { Customers, Leads, Investors, Owners, Mixed }

/// <summary>
/// A marketing audience: a named group of contacts that campaigns can target. The audience code
/// is generated as <c>AUD-####</c> and the audience can be deactivated to retire it from use.
/// </summary>
public sealed class MarketingAudience : AggregateRoot
{
    public const int MaxCodeLength = 20;
    public const int MaxNameLength = 120;
    public const int MaxDescriptionLength = 400;

    private static readonly Regex CodePattern = new(@"^[A-Z0-9_-]+$", RegexOptions.Compiled);

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AudienceSegment Segment { get; set; } = AudienceSegment.Customers;
    public string? Description { get; set; }
    public int EstimatedSize { get; set; }
    public bool IsActive { get; set; } = true;

    public static MarketingAudience Create(
        string code,
        string name,
        AudienceSegment segment,
        string? description,
        int estimatedSize)
    {
        var cleanCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (cleanCode.Length == 0)
            throw new DomainException("marketing.audience.code", "An audience code is required.");
        if (cleanCode.Length > MaxCodeLength)
            throw new DomainException("marketing.audience.code",
                $"The audience code must be {MaxCodeLength} characters or fewer.");
        if (!CodePattern.IsMatch(cleanCode))
            throw new DomainException("marketing.audience.code",
                "Use letters, numbers, hyphens or underscores for the audience code.");

        Validate(name, segment, description, estimatedSize);

        return new MarketingAudience
        {
            Code = cleanCode,
            Name = name.Trim(),
            Segment = segment,
            Description = Clean(description),
            EstimatedSize = estimatedSize,
            IsActive = true
        };
    }

    public void Update(
        string name,
        AudienceSegment segment,
        string? description,
        int estimatedSize)
    {
        Validate(name, segment, description, estimatedSize);

        Name = name.Trim();
        Segment = segment;
        Description = Clean(description);
        EstimatedSize = estimatedSize;
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string name,
        AudienceSegment segment,
        string? description,
        int estimatedSize)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("marketing.audience.name", "An audience name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("marketing.audience.name",
                $"The audience name must be {MaxNameLength} characters or fewer.");
        if (!Enum.IsDefined(segment))
            throw new DomainException("marketing.audience.segment", "Select a valid audience segment.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("marketing.audience.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (estimatedSize < 0)
            throw new DomainException("marketing.audience.size", "Estimated size cannot be negative.");
    }
}

/// <summary>
/// A marketing campaign targeting an optional audience. Campaigns move through
/// Draft → Scheduled → Active → Completed, or may be cancelled from any open state.
/// Results (leads, conversions, attributed revenue and actual spend) are recorded manually
/// once the campaign is active and feed the marketing dashboard.
/// </summary>
public sealed class Campaign : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxNameLength = 140;
    public const int MaxOwnerLength = 120;
    public const int MaxDescriptionLength = 600;
    public const int MaxNotesLength = 600;
    public const int MaxCancelReasonLength = 300;

    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public CampaignChannel Channel { get; set; } = CampaignChannel.Email;
    public CampaignObjective Objective { get; set; } = CampaignObjective.Awareness;
    public Guid? AudienceId { get; set; }
    public string? Owner { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Budget { get; set; }
    public decimal ActualSpend { get; set; }
    public int LeadsGenerated { get; set; }
    public int Conversions { get; set; }
    public decimal AttributedRevenue { get; set; }
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;
    public DateTimeOffset? ScheduledAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public static Campaign Create(
        string number,
        string name,
        CampaignChannel channel,
        CampaignObjective objective,
        Guid? audienceId,
        string? owner,
        DateOnly startDate,
        DateOnly endDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("marketing.campaign.number", "A campaign number is required.");

        Validate(name, channel, objective, owner, startDate, endDate, budget, description, notes);

        return new Campaign
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Channel = channel,
            Objective = objective,
            AudienceId = CleanId(audienceId),
            Owner = Clean(owner),
            StartDate = startDate,
            EndDate = endDate,
            Budget = budget,
            Description = Clean(description),
            Notes = Clean(notes),
            Status = CampaignStatus.Draft
        };
    }

    public void Update(
        string name,
        CampaignChannel channel,
        CampaignObjective objective,
        Guid? audienceId,
        string? owner,
        DateOnly startDate,
        DateOnly endDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (Status is not (CampaignStatus.Draft or CampaignStatus.Scheduled))
            throw new DomainException("marketing.campaign.locked",
                "Only draft or scheduled campaigns can be edited.");

        Validate(name, channel, objective, owner, startDate, endDate, budget, description, notes);

        Name = name.Trim();
        Channel = channel;
        Objective = objective;
        AudienceId = CleanId(audienceId);
        Owner = Clean(owner);
        StartDate = startDate;
        EndDate = endDate;
        Budget = budget;
        Description = Clean(description);
        Notes = Clean(notes);
    }

    public void Schedule(DateTimeOffset now)
    {
        if (Status != CampaignStatus.Draft)
            throw new DomainException("marketing.campaign.cannot_schedule",
                "Only a draft campaign can be scheduled.");

        Status = CampaignStatus.Scheduled;
        ScheduledAt = now;
    }

    public void Start(DateTimeOffset now)
    {
        if (Status is not (CampaignStatus.Draft or CampaignStatus.Scheduled))
            throw new DomainException("marketing.campaign.cannot_start",
                "Only a draft or scheduled campaign can be started.");

        Status = CampaignStatus.Active;
        StartedAt = now;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != CampaignStatus.Active)
            throw new DomainException("marketing.campaign.not_active",
                "Only an active campaign can be completed.");

        Status = CampaignStatus.Completed;
        CompletedAt = now;
    }

    public void Cancel(DateTimeOffset now, string? reason)
    {
        if (Status is not (CampaignStatus.Draft or CampaignStatus.Scheduled or CampaignStatus.Active))
            throw new DomainException("marketing.campaign.cannot_cancel",
                "Only a draft, scheduled or active campaign can be cancelled.");

        var cleanReason = Clean(reason);
        if (cleanReason is { Length: > MaxCancelReasonLength })
            throw new DomainException("marketing.campaign.cancel_reason",
                $"The cancellation reason must be {MaxCancelReasonLength} characters or fewer.");

        Status = CampaignStatus.Cancelled;
        CancelledAt = now;
        CancelReason = cleanReason ?? "Cancelled by user.";
    }

    public void RecordResults(
        int leadsGenerated,
        int conversions,
        decimal attributedRevenue,
        decimal actualSpend)
    {
        if (Status is not (CampaignStatus.Active or CampaignStatus.Completed))
            throw new DomainException("marketing.campaign.results_locked",
                "Results can only be recorded for active or completed campaigns.");
        if (leadsGenerated < 0)
            throw new DomainException("marketing.campaign.leads",
                "Leads generated cannot be negative.");
        if (conversions < 0)
            throw new DomainException("marketing.campaign.conversions",
                "Conversions cannot be negative.");
        if (conversions > leadsGenerated)
            throw new DomainException("marketing.campaign.conversions",
                "Conversions cannot exceed the leads generated.");
        if (attributedRevenue < 0)
            throw new DomainException("marketing.campaign.revenue",
                "Attributed revenue cannot be negative.");
        if (actualSpend < 0)
            throw new DomainException("marketing.campaign.spend",
                "Actual spend cannot be negative.");

        LeadsGenerated = leadsGenerated;
        Conversions = conversions;
        AttributedRevenue = attributedRevenue;
        ActualSpend = actualSpend;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Guid? CleanId(Guid? id) => id is null || id == Guid.Empty ? null : id;

    private static void Validate(
        string name,
        CampaignChannel channel,
        CampaignObjective objective,
        string? owner,
        DateOnly startDate,
        DateOnly endDate,
        decimal budget,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("marketing.campaign.name", "A campaign name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("marketing.campaign.name",
                $"The campaign name must be {MaxNameLength} characters or fewer.");
        if (!Enum.IsDefined(channel))
            throw new DomainException("marketing.campaign.channel", "Select a valid campaign channel.");
        if (!Enum.IsDefined(objective))
            throw new DomainException("marketing.campaign.objective", "Select a valid campaign objective.");
        if (owner is not null && owner.Trim().Length > MaxOwnerLength)
            throw new DomainException("marketing.campaign.owner",
                $"The owner must be {MaxOwnerLength} characters or fewer.");
        if (startDate == default || endDate == default)
            throw new DomainException("marketing.campaign.dates", "Enter a valid start and end date.");
        if (endDate < startDate)
            throw new DomainException("marketing.campaign.dates",
                "The end date cannot be before the start date.");
        if (budget < 0)
            throw new DomainException("marketing.campaign.budget", "Budget cannot be negative.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("marketing.campaign.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (notes is not null && notes.Trim().Length > MaxNotesLength)
            throw new DomainException("marketing.campaign.notes",
                $"The notes must be {MaxNotesLength} characters or fewer.");
    }
}
