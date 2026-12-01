using Rems.Modules.Customers.Domain;

namespace Rems.Modules.Customers.Features.Customers;

internal static class CustomerMapping
{
    public static CustomerDto ToDto(this Customer customer, bool revealSensitive) => new(
        customer.Id,
        customer.Number,
        customer.Type.ToString(),
        customer.DisplayName,
        customer.FirstName,
        customer.LastName,
        customer.CompanyName,
        customer.RegistrationNumber,
        customer.Email,
        customer.Phone,
        customer.WhatsApp,
        customer.AlternatePhone,
        customer.DateOfBirth,
        customer.Gender,
        customer.Nationality,
        customer.Occupation,
        customer.Employer,
        customer.AddressLine1,
        customer.AddressLine2,
        customer.City,
        customer.State,
        customer.Country,
        customer.PostalCode,
        customer.IdentificationType,
        revealSensitive ? customer.IdentificationNumber : Mask(customer.IdentificationNumber),
        customer.IdentificationExpiry,
        customer.TaxId,
        revealSensitive ? customer.Bvn : Mask(customer.Bvn),
        customer.KycStatus.ToString(),
        customer.RiskRating.ToString(),
        customer.Status.ToString(),
        customer.StatusReason,
        customer.OwnerUserId,
        customer.Source,
        customer.CreditLimit,
        customer.Currency,
        customer.HealthScore,
        customer.ChurnRisk.ToString(),
        customer.ConsentMarketing,
        customer.PreferredChannel,
        customer.PreferredLanguage,
        customer.TimeZone,
        customer.Notes,
        customer.Tags,
        revealSensitive,
        customer.CreatedAt);

    public static string? Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= 4 ? "••••" : $"••••{trimmed[^4..]}";
    }
}
