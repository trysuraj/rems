using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Crm.Domain;

public enum LeadStatus { New, Contacted, Qualified, VisitScheduled, Negotiation, Won, Lost, Merged }

public enum LeadSourceType { Website, WalkIn, Referral, Campaign, Broker, Phone, Social, Other }

public enum ActivityType { Call, Email, Meeting, SiteVisit, Task, Note }

public sealed class Lead : AggregateRoot
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public LeadSourceType Source { get; set; } = LeadSourceType.Website;
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public int Score { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string? Interest { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public string Currency { get; set; } = "USD";
    public string? Notes { get; set; }
    public bool MarketingConsent { get; set; }
    public Guid? ConvertedCustomerId { get; set; }
    public DateTimeOffset? ConvertedAt { get; set; }
    public string? LostReason { get; set; }

    public ICollection<LeadActivity> Activities { get; set; } = [];

    public string FullName => $"{FirstName} {LastName}".Trim();

    public static Lead Create(string firstName, string lastName, string? email, string? phone, LeadSourceType source, string? interest, decimal? budgetMin, decimal? budgetMax)
    {
        if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
            throw new DomainException("lead.name.required", "A lead needs at least a first or last name.");
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phone))
            throw new DomainException("lead.contact.required", "A lead needs an email address or a phone number.");
        if (budgetMin.HasValue && budgetMax.HasValue && budgetMin > budgetMax)
            throw new DomainException("lead.budget.invalid", "Minimum budget cannot exceed maximum budget.");

        return new Lead
        {
            FirstName = firstName?.Trim() ?? string.Empty,
            LastName = lastName?.Trim() ?? string.Empty,
            Email = email?.Trim().ToLowerInvariant(),
            Phone = phone?.Trim(),
            Source = source,
            Interest = interest?.Trim(),
            BudgetMin = budgetMin,
            BudgetMax = budgetMax,
            Status = LeadStatus.New
        };
    }

    public void ChangeStatus(LeadStatus status, string? reason)
    {
        if (Status is LeadStatus.Won or LeadStatus.Lost or LeadStatus.Merged)
            throw new DomainException("lead.terminal", "A closed lead cannot change status; reopen it first.");

        if (status == LeadStatus.Lost)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new DomainException("lead.lost.reason", "A lost reason is required.");
            LostReason = reason.Trim();
        }

        Status = status;
    }

    public void Convert(Guid customerId, DateTimeOffset at)
    {
        if (ConvertedCustomerId.HasValue) return;
        if (Status == LeadStatus.Lost) throw new DomainException("lead.lost", "A lost lead cannot be converted.");

        ConvertedCustomerId = customerId;
        ConvertedAt = at;
        Status = LeadStatus.Won;
    }
}

public sealed class LeadActivity : Entity
{
    public Guid LeadId { get; set; }
    public ActivityType Type { get; set; } = ActivityType.Note;
    public string Subject { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid? OwnerUserId { get; set; }
    public Lead? Lead { get; set; }
}

public sealed class Opportunity : AggregateRoot
{
    public Guid? LeadId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Stage { get; set; } = "Qualification";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public int Probability { get; set; }
    public DateOnly? ExpectedCloseDate { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string? Notes { get; set; }
}
