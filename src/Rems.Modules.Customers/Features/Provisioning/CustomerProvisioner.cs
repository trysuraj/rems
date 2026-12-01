using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Customers.Features.Customers;
using Rems.SharedKernel.Abstractions;

namespace Rems.Modules.Customers.Features.Provisioning;

/// <summary>
/// Creates the customer that a won CRM lead becomes. Idempotent on email/phone so a
/// retried conversion never duplicates the master record.
/// </summary>
internal sealed class CustomerProvisioner(
    IApplicationDbContext db,
    ICurrentUser currentUser) : ICustomerProvisioner
{
    public async Task<Guid> ProvisionFromLeadAsync(
        CustomerProvisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        var existing = await db.Set<Customer>()
            .Where(c => (email != null && c.Email == email) || (phone != null && c.Phone == phone))
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing != Guid.Empty) return existing;

        var number = await CustomerNumbers.NextAsync(db, cancellationToken);
        var customer = Customer.Create(
            number,
            CustomerType.Individual,
            request.FirstName,
            request.LastName,
            null,
            null,
            email,
            phone,
            "Unspecified",
            request.Currency,
            request.OwnerUserId ?? currentUser.UserId,
            "CRM");

        customer.Notes = string.IsNullOrWhiteSpace(request.Interest)
            ? $"Created from lead {request.LeadId}."
            : $"Created from lead {request.LeadId}. Interest: {request.Interest.Trim()}";

        db.Set<Customer>().Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        return customer.Id;
    }
}
