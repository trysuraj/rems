namespace Rems.Core.Persistence;

/// <summary>
/// Cross-module contract used by CRM when a qualified lead becomes a customer.
/// The customers module owns the implementation so CRM never references its assembly.
/// </summary>
public sealed record CustomerProvisionRequest(
    Guid LeadId,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string Currency,
    string? Interest,
    Guid? OwnerUserId);

public interface ICustomerProvisioner
{
    /// <summary>
    /// Creates (or returns) the customer for a converted lead. Implementations must be
    /// idempotent on normalized email/phone so retries never duplicate a customer.
    /// </summary>
    Task<Guid> ProvisionFromLeadAsync(CustomerProvisionRequest request, CancellationToken cancellationToken = default);
}
