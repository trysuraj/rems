using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Customers.Domain;

public enum CustomerType { Individual, Company, Joint, Trust }

public enum CustomerStatus { Onboarding, Active, Suspended, Closed, Blacklisted }

public enum KycStatus { NotStarted, Pending, Verified, Rejected, Expired }

public enum RiskRating { Low, Medium, High }

public enum KycDocumentType
{
    Passport, NationalId, DriverLicense, UtilityBill, CacCertificate, BoardResolution, ProofOfAddress, Other
}

public enum KycDocumentStatus { Pending, Verified, Rejected, Expired }

public enum InteractionChannel { Call, Email, Meeting, Sms, WhatsApp, WalkIn, Portal, Letter }

public enum InteractionDirection { Inbound, Outbound }

/// <summary>
/// Customer master record. Owns KYC evidence and the care interaction timeline; contracts,
/// statements and payments live in their own modules and link back by customer id.
/// </summary>
public sealed class Customer : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public CustomerType Type { get; set; } = CustomerType.Individual;

    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? RegistrationNumber { get; set; }

    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? WhatsApp { get; set; }
    public string? AlternatePhone { get; set; }

    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Nationality { get; set; }
    public string? Occupation { get; set; }
    public string? Employer { get; set; }

    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }

    public string? IdentificationType { get; set; }
    public string? IdentificationNumber { get; set; }
    public DateOnly? IdentificationExpiry { get; set; }
    public string? TaxId { get; set; }
    public string? Bvn { get; set; }

    public KycStatus KycStatus { get; set; } = KycStatus.NotStarted;
    public RiskRating RiskRating { get; set; } = RiskRating.Low;
    public CustomerStatus Status { get; set; } = CustomerStatus.Onboarding;
    public string? StatusReason { get; set; }

    public Guid? OwnerUserId { get; set; }
    public string? Source { get; set; }
    public decimal CreditLimit { get; set; }
    public string Currency { get; set; } = "USD";

    public int HealthScore { get; set; } = 50;
    public RiskRating ChurnRisk { get; set; } = RiskRating.Low;

    public bool ConsentMarketing { get; set; }
    public string? PreferredChannel { get; set; }
    public string? PreferredLanguage { get; set; }
    public string? TimeZone { get; set; }

    public Guid? PortalUserId { get; set; }
    public DateTimeOffset? PortalInvitedAt { get; set; }
    public DateTimeOffset? PortalLastLoginAt { get; set; }

    public string? Notes { get; set; }
    public string? Tags { get; set; }

    public ICollection<KycDocument> KycDocuments { get; set; } = [];
    public ICollection<CustomerInteraction> Interactions { get; set; } = [];

    public string DisplayName => Type == CustomerType.Company
        ? CompanyName?.Trim() ?? string.Empty
        : $"{FirstName} {LastName}".Trim();

    public static Customer Create(
        string number,
        CustomerType type,
        string? firstName,
        string? lastName,
        string? companyName,
        string? registrationNumber,
        string? email,
        string? phone,
        string? country,
        string currency,
        Guid? ownerUserId,
        string? source)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("customer.number.required", "A customer number is required.");
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phone))
            throw new DomainException("customer.contact.required", "A customer needs an email address or a phone number.");
        if (string.IsNullOrWhiteSpace(country))
            throw new DomainException("customer.country.required", "A customer country is required.");

        var customer = new Customer
        {
            Number = number.Trim().ToUpperInvariant(),
            Type = type,
            FirstName = Clean(firstName),
            LastName = Clean(lastName),
            CompanyName = Clean(companyName),
            RegistrationNumber = Clean(registrationNumber),
            Email = NormalizeEmail(email),
            Phone = Clean(phone),
            Country = Clean(country),
            Currency = NormalizeCurrency(currency),
            OwnerUserId = ownerUserId,
            Source = Clean(source)
        };

        customer.EnsureIdentity();
        return customer;
    }

    public void UpdateClassification(CustomerType type, string? firstName, string? lastName, string? companyName, string? registrationNumber)
    {
        Type = type;
        FirstName = Clean(firstName);
        LastName = Clean(lastName);
        CompanyName = Clean(companyName);
        RegistrationNumber = Clean(registrationNumber);
        EnsureIdentity();
    }

    public void UpdateContact(string? email, string? phone, string? whatsApp, string? alternatePhone)
    {
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phone))
            throw new DomainException("customer.contact.required", "A customer needs an email address or a phone number.");

        Email = NormalizeEmail(email);
        Phone = Clean(phone);
        WhatsApp = Clean(whatsApp);
        AlternatePhone = Clean(alternatePhone);
    }

    public void UpdateAddress(string? line1, string? line2, string? city, string? state, string? country, string? postalCode)
    {
        if (string.IsNullOrWhiteSpace(country))
            throw new DomainException("customer.country.required", "A customer country is required.");

        AddressLine1 = Clean(line1);
        AddressLine2 = Clean(line2);
        City = Clean(city);
        State = Clean(state);
        Country = Clean(country);
        PostalCode = Clean(postalCode);
    }

    public void UpdateProfileDetails(DateOnly? dateOfBirth, string? gender, string? nationality, string? occupation, string? employer)
    {
        if (dateOfBirth.HasValue && dateOfBirth.Value > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new DomainException("customer.dob.invalid", "Date of birth cannot be in the future.");

        DateOfBirth = dateOfBirth;
        Gender = Clean(gender);
        Nationality = Clean(nationality);
        Occupation = Clean(occupation);
        Employer = Clean(employer);
    }

    public void UpdateCompliance(
        string? identificationType,
        string? identificationNumber,
        DateOnly? identificationExpiry,
        string? taxId,
        string? bvn,
        RiskRating riskRating)
    {
        IdentificationType = Clean(identificationType);
        IdentificationNumber = Clean(identificationNumber);
        IdentificationExpiry = identificationExpiry;
        TaxId = Clean(taxId);
        Bvn = Clean(bvn);
        RiskRating = riskRating;
    }

    public void UpdatePreferences(
        bool consentMarketing,
        string? preferredChannel,
        string? preferredLanguage,
        string? timeZone,
        decimal creditLimit,
        string currency)
    {
        if (creditLimit < 0)
            throw new DomainException("customer.credit.invalid", "Credit limit cannot be negative.");

        ConsentMarketing = consentMarketing;
        PreferredChannel = Clean(preferredChannel);
        PreferredLanguage = Clean(preferredLanguage);
        TimeZone = Clean(timeZone);
        CreditLimit = creditLimit;
        Currency = NormalizeCurrency(currency);
    }

    public void ChangeStatus(CustomerStatus status, string? reason)
    {
        if (status == CustomerStatus.Blacklisted && string.IsNullOrWhiteSpace(reason))
            throw new DomainException("customer.blacklist.reason", "A reason is required to blacklist a customer.");
        if (Status == CustomerStatus.Blacklisted && status != CustomerStatus.Blacklisted && string.IsNullOrWhiteSpace(reason))
            throw new DomainException("customer.reinstate.reason", "A reason is required to reinstate a blacklisted customer.");

        Status = status;
        StatusReason = Clean(reason);
    }

    public void SetHealth(int score, RiskRating churnRisk)
    {
        HealthScore = Math.Clamp(score, 0, 100);
        ChurnRisk = churnRisk;
    }

    public KycDocument AddKycDocument(
        KycDocumentType type,
        string? reference,
        string? fileName,
        DateOnly? issuedAt,
        DateOnly? expiresAt,
        string? notes)
    {
        if (Status == CustomerStatus.Closed)
            throw new DomainException("customer.closed", "KYC evidence cannot be added to a closed customer.");
        if (expiresAt.HasValue && issuedAt.HasValue && expiresAt < issuedAt)
            throw new DomainException("kyc.expiry.invalid", "Expiry cannot be before the issue date.");

        var document = new KycDocument
        {
            CustomerId = Id,
            DocumentType = type,
            Status = KycDocumentStatus.Pending,
            Reference = Clean(reference),
            FileName = Clean(fileName),
            IssuedAt = issuedAt,
            ExpiresAt = expiresAt,
            Notes = Clean(notes)
        };

        KycDocuments.Add(document);
        RecalculateKycStatus(DateTimeOffset.UtcNow);
        return document;
    }

    public void VerifyKycDocument(Guid documentId, Guid? by, DateTimeOffset now)
    {
        var document = FindDocument(documentId);
        document.Verify(by, now);
        RecalculateKycStatus(now);
    }

    public void RejectKycDocument(Guid documentId, string reason, Guid? by, DateTimeOffset now)
    {
        var document = FindDocument(documentId);
        document.Reject(reason, by, now);
        RecalculateKycStatus(now);
    }

    private KycDocument FindDocument(Guid documentId) =>
        KycDocuments.FirstOrDefault(d => d.Id == documentId)
        ?? throw new NotFoundException("KYC document", documentId);

    private void RecalculateKycStatus(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var usable = KycDocuments.Where(d => !d.ExpiresAt.HasValue || d.ExpiresAt >= today).ToArray();

        KycStatus = usable.Any(d => d.Status == KycDocumentStatus.Verified)
            ? KycStatus.Verified
            : usable.Any(d => d.Status == KycDocumentStatus.Pending)
                ? KycStatus.Pending
                : usable.Any(d => d.Status == KycDocumentStatus.Rejected)
                    ? KycStatus.Rejected
                    : KycStatus.NotStarted;
    }

    private void EnsureIdentity()
    {
        if (Type == CustomerType.Company)
        {
            if (string.IsNullOrWhiteSpace(CompanyName))
                throw new DomainException("customer.company.required", "A company customer needs a company name.");
            if (string.IsNullOrWhiteSpace(RegistrationNumber))
                throw new DomainException("customer.registration.required", "A company customer needs a registration number.");
        }
        else if (string.IsNullOrWhiteSpace(FirstName) && string.IsNullOrWhiteSpace(LastName))
        {
            throw new DomainException("customer.name.required", "A customer needs a first or last name.");
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    private static string NormalizeCurrency(string? currency) =>
        string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();
}

public sealed class KycDocument : Entity
{
    public Guid CustomerId { get; set; }
    public KycDocumentType DocumentType { get; set; }
    public KycDocumentStatus Status { get; set; } = KycDocumentStatus.Pending;
    public string? Reference { get; set; }
    public string? FileName { get; set; }
    public DateOnly? IssuedAt { get; set; }
    public DateOnly? ExpiresAt { get; set; }
    public Guid? VerifiedBy { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public string? RejectionReason { get; set; }
    public string? Notes { get; set; }

    public Customer? Customer { get; set; }

    public void Verify(Guid? by, DateTimeOffset now)
    {
        if (Status == KycDocumentStatus.Verified) return;
        if (ExpiresAt.HasValue && ExpiresAt.Value < DateOnly.FromDateTime(now.UtcDateTime))
            throw new DomainException("kyc.expired", "An expired document cannot be verified.");

        Status = KycDocumentStatus.Verified;
        VerifiedBy = by;
        VerifiedAt = now;
        RejectionReason = null;
    }

    public void Reject(string reason, Guid? by, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("kyc.rejection.reason", "A rejection reason is required.");

        Status = KycDocumentStatus.Rejected;
        RejectionReason = reason.Trim();
        VerifiedBy = by;
        VerifiedAt = now;
    }
}

public sealed class CustomerInteraction : Entity
{
    public Guid CustomerId { get; set; }
    public InteractionChannel Channel { get; set; } = InteractionChannel.Call;
    public InteractionDirection Direction { get; set; } = InteractionDirection.Outbound;
    public string Subject { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? Outcome { get; set; }
    public int? DurationMinutes { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? OwnerUserId { get; set; }
    public DateTimeOffset? FollowUpAt { get; set; }

    public Customer? Customer { get; set; }

    public static CustomerInteraction Log(
        Guid customerId,
        InteractionChannel channel,
        InteractionDirection direction,
        string subject,
        string? notes,
        string? outcome,
        int? durationMinutes,
        DateTimeOffset occurredAt,
        Guid? ownerUserId,
        DateTimeOffset? followUpAt)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new DomainException("interaction.subject.required", "An interaction subject is required.");
        if (durationMinutes is < 0)
            throw new DomainException("interaction.duration.invalid", "Duration cannot be negative.");

        return new CustomerInteraction
        {
            CustomerId = customerId,
            Channel = channel,
            Direction = direction,
            Subject = subject.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Outcome = string.IsNullOrWhiteSpace(outcome) ? null : outcome.Trim(),
            DurationMinutes = durationMinutes,
            OccurredAt = occurredAt,
            OwnerUserId = ownerUserId,
            FollowUpAt = followUpAt
        };
    }
}
