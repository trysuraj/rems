using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Infrastructure.Persistence;
using Rems.Infrastructure.Security;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Customers.Features.Provisioning;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class CustomerDomainTests
{
    private static Customer NewCustomer() =>
        Customer.Create("cus-000010", CustomerType.Individual, " Grace ", " Kimaro ",
            null, null, " GRACE@Example.com ", "+255 754 100 200", "Tanzania", "usd", null, "Referral");

    [Fact]
    public void Create_normalises_number_email_and_currency()
    {
        var customer = NewCustomer();

        Assert.Equal("CUS-000010", customer.Number);
        Assert.Equal("grace@example.com", customer.Email);
        Assert.Equal("Grace", customer.FirstName);
        Assert.Equal("USD", customer.Currency);
        Assert.Equal("Grace Kimaro", customer.DisplayName);
        Assert.Equal(CustomerStatus.Onboarding, customer.Status);
    }

    [Theory]
    [InlineData(null, null, "Tanzania")]
    [InlineData("Grace", "Kimaro", null)]
    [InlineData("Grace", "Kimaro", " ")]
    public void Create_requires_contact_and_country(string? email, string? phone, string? country)
    {
        Assert.Throws<DomainException>(() =>
            Customer.Create("CUS-1", CustomerType.Individual, "Grace", "Kimaro", null, null,
                email, phone, country, "USD", null, null));
    }

    [Fact]
    public void Company_requires_name_and_registration_number()
    {
        Assert.Throws<DomainException>(() =>
            Customer.Create("CUS-2", CustomerType.Company, null, null, "Acme Ltd", null,
                "ops@acme.test", null, "Tanzania", "USD", null, null));

        var company = Customer.Create("CUS-3", CustomerType.Company, null, null, "Acme Ltd", "REG-1",
            "ops@acme.test", null, "Tanzania", "USD", null, null);

        Assert.Equal("Acme Ltd", company.DisplayName);
    }

    [Fact]
    public void Verifying_a_document_raises_kyc_status()
    {
        var customer = NewCustomer();
        var document = customer.AddKycDocument(
            KycDocumentType.NationalId, "NIDA-1", "id.pdf",
            new DateOnly(2020, 1, 1), new DateOnly(2035, 1, 1), null);

        Assert.Equal(KycStatus.Pending, customer.KycStatus);

        var now = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);
        customer.VerifyKycDocument(document.Id, Guid.NewGuid(), now);

        Assert.Equal(KycStatus.Verified, customer.KycStatus);
        Assert.Equal(KycDocumentStatus.Verified, document.Status);
        Assert.Equal(now, document.VerifiedAt);
    }

    [Fact]
    public void Expired_document_cannot_be_verified()
    {
        var customer = NewCustomer();
        var document = customer.AddKycDocument(
            KycDocumentType.Passport, "P-1", null,
            new DateOnly(2010, 1, 1), new DateOnly(2020, 1, 1), null);

        Assert.Equal(KycStatus.NotStarted, customer.KycStatus);

        var error = Assert.Throws<DomainException>(() =>
            customer.VerifyKycDocument(document.Id, null, new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)));

        Assert.Equal("kyc.expired", error.Code);
    }

    [Fact]
    public void Rejecting_a_document_records_the_reason()
    {
        var customer = NewCustomer();
        var document = customer.AddKycDocument(KycDocumentType.UtilityBill, "UB-1", null, null, null, null);

        customer.RejectKycDocument(document.Id, "Unreadable scan", Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(KycDocumentStatus.Rejected, document.Status);
        Assert.Equal("Unreadable scan", document.RejectionReason);
        Assert.Equal(KycStatus.Rejected, customer.KycStatus);
    }

    [Fact]
    public void Blacklisting_requires_a_reason()
    {
        var customer = NewCustomer();

        Assert.Throws<DomainException>(() => customer.ChangeStatus(CustomerStatus.Blacklisted, null));

        customer.ChangeStatus(CustomerStatus.Blacklisted, "Confirmed fraud");
        Assert.Equal(CustomerStatus.Blacklisted, customer.Status);
    }

    [Fact]
    public void Interaction_requires_a_subject()
    {
        Assert.Throws<DomainException>(() => CustomerInteraction.Log(
            Guid.NewGuid(), InteractionChannel.Call, InteractionDirection.Outbound,
            " ", null, null, null, DateTimeOffset.UtcNow, null, null));
    }
}

public class CustomerProvisionerTests
{
    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 5, 1, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class TestUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Email => "sales@rems.local";
        public string? DisplayName => "Sales User";
        public bool IsAuthenticated => true;
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "unit-test";
        public string? CorrelationId => "test-correlation";
    }

    private static RemsDbContext NewContext(ICurrentUser user) =>
        new(
            new DbContextOptionsBuilder<RemsDbContext>()
                .UseInMemoryDatabase($"rems-customers-{Guid.NewGuid()}")
                .Options,
            new FixedClock(),
            user,
            new AesGcmSecretProtector("unit-test-field-encryption-key"));

    [Fact]
    public async Task Provisioning_a_lead_is_idempotent_and_normalises_email()
    {
        var user = new TestUser();
        await using var db = NewContext(user);
        var provisioner = new CustomerProvisioner(db, user);

        var request = new CustomerProvisionRequest(
            Guid.NewGuid(), "Neema", "Mushi", " Neema.Mushi@Example.com ", "+255 712 300 401",
            "usd", "Palm Grove plot", user.UserId);

        var first = await provisioner.ProvisionFromLeadAsync(request);
        var second = await provisioner.ProvisionFromLeadAsync(request);

        Assert.Equal(first, second);
        var customer = await db.Customers.SingleAsync();
        Assert.Equal("neema.mushi@example.com", customer.Email);
        Assert.Equal("CUS-000001", customer.Number);
        Assert.Equal("CRM", customer.Source);
        Assert.Equal("Unspecified", customer.Country);
        Assert.Equal("USD", customer.Currency);
    }

    [Fact]
    public async Task Provisioning_matches_an_existing_customer_by_phone()
    {
        var user = new TestUser();
        await using var db = NewContext(user);
        var provisioner = new CustomerProvisioner(db, user);

        var existing = Customer.Create("CUS-000001", CustomerType.Individual, "Grace", "Kimaro",
            null, null, null, "+255 754 100 200", "Tanzania", "USD", null, "Referral");
        db.Customers.Add(existing);
        await db.SaveChangesAsync();

        var id = await provisioner.ProvisionFromLeadAsync(new CustomerProvisionRequest(
            Guid.NewGuid(), "Grace", "Kimaro", null, "+255 754 100 200", "USD", null, null));

        Assert.Equal(existing.Id, id);
        Assert.Equal(1, await db.Customers.CountAsync());
    }
}

public class SecretProtectorTests
{
    private readonly AesGcmSecretProtector _protector = new("unit-test-field-encryption-key");

    [Fact]
    public void Protect_round_trips_and_uses_the_versioned_prefix()
    {
        var protectedValue = _protector.Protect("19870412-00123");

        Assert.NotNull(protectedValue);
        Assert.StartsWith("enc:v1:", protectedValue);
        Assert.NotEqual("19870412-00123", protectedValue);
        Assert.Equal("19870412-00123", _protector.Unprotect(protectedValue));
    }

    [Fact]
    public void Protect_is_non_deterministic_but_unprotects_plaintext_unchanged()
    {
        var first = _protector.Protect("22110033445");
        var second = _protector.Protect("22110033445");

        Assert.NotEqual(first, second);
        Assert.Equal("plain", _protector.Unprotect("plain"));
        Assert.Null(_protector.Protect(null));
    }
}
