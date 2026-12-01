using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Customers.Features.Customers;

public sealed record CustomerListItemDto(
    Guid Id,
    string Number,
    string DisplayName,
    string Type,
    string? Email,
    string? Phone,
    string? City,
    string? Country,
    string KycStatus,
    string Status,
    string RiskRating,
    int HealthScore,
    string? Owner,
    DateTimeOffset CreatedAt);

public sealed record CustomerDto(
    Guid Id,
    string Number,
    string Type,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? RegistrationNumber,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? AlternatePhone,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Nationality,
    string? Occupation,
    string? Employer,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string? IdentificationType,
    string? IdentificationNumber,
    DateOnly? IdentificationExpiry,
    string? TaxId,
    string? Bvn,
    string KycStatus,
    string RiskRating,
    string Status,
    string? StatusReason,
    Guid? OwnerUserId,
    string? Source,
    decimal CreditLimit,
    string Currency,
    int HealthScore,
    string ChurnRisk,
    bool ConsentMarketing,
    string? PreferredChannel,
    string? PreferredLanguage,
    string? TimeZone,
    string? Notes,
    string? Tags,
    bool SensitiveVisible,
    DateTimeOffset CreatedAt);

public sealed record CustomerSummaryDto(int Total, int Active, int Onboarding, int KycVerified, int AtRisk);

public sealed record CreateCustomerCommand(
    CustomerType Type,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? RegistrationNumber,
    string? Email,
    string? Phone,
    string? Country,
    string? City,
    string? IdentificationType,
    string? IdentificationNumber,
    string Currency,
    decimal CreditLimit,
    bool ConsentMarketing,
    string? Notes,
    string? Source) : ICommand<CustomerDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.create";
}

internal sealed class CreateCustomerValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerValidator()
    {
        RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.FirstName).MaximumLength(80);
        RuleFor(x => x.LastName).MaximumLength(80);
        RuleFor(x => x.CompanyName).MaximumLength(200);
        RuleFor(x => x.RegistrationNumber).MaximumLength(80);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(80);
        RuleFor(x => x.City).MaximumLength(80);
        RuleFor(x => x.IdentificationType).MaximumLength(40);
        RuleFor(x => x.IdentificationNumber).MaximumLength(120);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Source).MaximumLength(80);
    }
}

internal sealed class CreateCustomerHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : ICommandHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var duplicate = await db.Set<Customer>().AnyAsync(c => c.Email == email, cancellationToken);
            if (duplicate) throw new ConflictException($"A customer with email '{email}' already exists.");
        }

        var number = await CustomerNumbers.NextAsync(db, cancellationToken);
        var customer = Customer.Create(
            number,
            request.Type,
            request.FirstName,
            request.LastName,
            request.CompanyName,
            request.RegistrationNumber,
            request.Email,
            request.Phone,
            request.Country,
            request.Currency,
            currentUser.UserId,
            request.Source);

        customer.City = Clean(request.City);
        customer.UpdateCompliance(request.IdentificationType, request.IdentificationNumber, null, null, null, RiskRating.Low);
        customer.UpdatePreferences(request.ConsentMarketing, "Email", null, null, request.CreditLimit, request.Currency);
        customer.Notes = Clean(request.Notes);

        db.Set<Customer>().Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        return customer.ToDto(revealSensitive: true);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record ListCustomersQuery(
    CustomerStatus? Status,
    KycStatus? KycStatus,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<CustomerListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.read";
}

internal sealed class ListCustomersHandler(IApplicationDbContext db)
    : IQueryHandler<ListCustomersQuery, PagedResult<CustomerListItemDto>>
{
    public async Task<PagedResult<CustomerListItemDto>> Handle(ListCustomersQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Customer>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);
        if (request.KycStatus.HasValue) query = query.Where(c => c.KycStatus == request.KycStatus.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c =>
                c.Number.Contains(term) ||
                (c.FirstName != null && c.FirstName.Contains(term)) ||
                (c.LastName != null && c.LastName.Contains(term)) ||
                (c.CompanyName != null && c.CompanyName.Contains(term)) ||
                (c.Email != null && c.Email.Contains(term)) ||
                (c.Phone != null && c.Phone.Contains(term)) ||
                (c.City != null && c.City.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(c => new CustomerListItemDto(
                c.Id,
                c.Number,
                c.Type == CustomerType.Company
                    ? c.CompanyName ?? string.Empty
                    : ((c.FirstName ?? string.Empty) + " " + (c.LastName ?? string.Empty)).Trim(),
                c.Type.ToString(),
                c.Email,
                c.Phone,
                c.City,
                c.Country,
                c.KycStatus.ToString(),
                c.Status.ToString(),
                c.RiskRating.ToString(),
                c.HealthScore,
                db.Set<AppUser>().Where(u => u.Id == c.OwnerUserId).Select(u => u.DisplayName).FirstOrDefault(),
                c.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerListItemDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetCustomerQuery(Guid Id) : IQuery<CustomerDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.read";
}

internal sealed class GetCustomerHandler(IApplicationDbContext db, IAccessService access, ICurrentUser currentUser)
    : IQueryHandler<GetCustomerQuery, CustomerDto>
{
    public async Task<CustomerDto> Handle(GetCustomerQuery request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Customer", request.Id);

        var reveal = await SensitiveAccess.CanRevealAsync(access, currentUser, cancellationToken);
        return customer.ToDto(reveal);
    }
}

public sealed record CustomerSummaryQuery : IQuery<CustomerSummaryDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.read";
}

internal sealed class CustomerSummaryHandler(IApplicationDbContext db)
    : IQueryHandler<CustomerSummaryQuery, CustomerSummaryDto>
{
    public async Task<CustomerSummaryDto> Handle(CustomerSummaryQuery request, CancellationToken cancellationToken)
    {
        var query = db.Set<Customer>().AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var active = await query.CountAsync(c => c.Status == CustomerStatus.Active, cancellationToken);
        var onboarding = await query.CountAsync(c => c.Status == CustomerStatus.Onboarding, cancellationToken);
        var verified = await query.CountAsync(c => c.KycStatus == KycStatus.Verified, cancellationToken);
        var atRisk = await query.CountAsync(c => c.RiskRating == RiskRating.High || c.ChurnRisk == RiskRating.High, cancellationToken);

        return new CustomerSummaryDto(total, active, onboarding, verified, atRisk);
    }
}

public sealed record UpdateCustomerCommand(
    Guid Id,
    CustomerType Type,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? RegistrationNumber,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? AlternatePhone,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Nationality,
    string? Occupation,
    string? Employer,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string? IdentificationType,
    string? IdentificationNumber,
    DateOnly? IdentificationExpiry,
    string? TaxId,
    string? Bvn,
    RiskRating RiskRating,
    decimal CreditLimit,
    string Currency,
    bool ConsentMarketing,
    string? PreferredChannel,
    string? PreferredLanguage,
    string? TimeZone,
    string? Notes,
    string? Tags) : ICommand<CustomerDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.update";
}

internal sealed class UpdateCustomerValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerValidator()
    {
        RuleFor(x => x.Email).EmailAddress().MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.WhatsApp).MaximumLength(40);
        RuleFor(x => x.AlternatePhone).MaximumLength(40);
        RuleFor(x => x.FirstName).MaximumLength(80);
        RuleFor(x => x.LastName).MaximumLength(80);
        RuleFor(x => x.CompanyName).MaximumLength(200);
        RuleFor(x => x.RegistrationNumber).MaximumLength(80);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(80);
        RuleFor(x => x.City).MaximumLength(80);
        RuleFor(x => x.State).MaximumLength(80);
        RuleFor(x => x.PostalCode).MaximumLength(20);
        RuleFor(x => x.AddressLine1).MaximumLength(200);
        RuleFor(x => x.AddressLine2).MaximumLength(200);
        RuleFor(x => x.Gender).MaximumLength(40);
        RuleFor(x => x.Nationality).MaximumLength(80);
        RuleFor(x => x.Occupation).MaximumLength(120);
        RuleFor(x => x.Employer).MaximumLength(160);
        RuleFor(x => x.IdentificationType).MaximumLength(40);
        RuleFor(x => x.IdentificationNumber).MaximumLength(120);
        RuleFor(x => x.TaxId).MaximumLength(60);
        RuleFor(x => x.Bvn).MaximumLength(40);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PreferredChannel).MaximumLength(40);
        RuleFor(x => x.PreferredLanguage).MaximumLength(40);
        RuleFor(x => x.TimeZone).MaximumLength(80);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Tags).MaximumLength(500);
    }
}

internal sealed class UpdateCustomerHandler(IApplicationDbContext db, IAccessService access, ICurrentUser currentUser)
    : ICommandHandler<UpdateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Customer", request.Id);

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var duplicate = await db.Set<Customer>().AnyAsync(c => c.Email == email && c.Id != request.Id, cancellationToken);
            if (duplicate) throw new ConflictException($"A customer with email '{email}' already exists.");
        }

        customer.UpdateClassification(request.Type, request.FirstName, request.LastName, request.CompanyName, request.RegistrationNumber);
        customer.UpdateContact(request.Email, request.Phone, request.WhatsApp, request.AlternatePhone);
        customer.UpdateAddress(request.AddressLine1, request.AddressLine2, request.City, request.State, request.Country, request.PostalCode);
        customer.UpdateProfileDetails(request.DateOfBirth, request.Gender, request.Nationality, request.Occupation, request.Employer);
        customer.UpdateCompliance(request.IdentificationType, request.IdentificationNumber, request.IdentificationExpiry, request.TaxId, request.Bvn, request.RiskRating);
        customer.UpdatePreferences(request.ConsentMarketing, request.PreferredChannel, request.PreferredLanguage, request.TimeZone, request.CreditLimit, request.Currency);
        customer.Notes = Clean(request.Notes);
        customer.Tags = Clean(request.Tags);

        await db.SaveChangesAsync(cancellationToken);

        var reveal = await SensitiveAccess.CanRevealAsync(access, currentUser, cancellationToken);
        return customer.ToDto(reveal);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record ChangeCustomerStatusCommand(Guid Id, CustomerStatus Status, string? Reason)
    : ICommand<CustomerDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.customers.update";
}

internal sealed class ChangeCustomerStatusHandler(IApplicationDbContext db, IAccessService access, ICurrentUser currentUser)
    : ICommandHandler<ChangeCustomerStatusCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(ChangeCustomerStatusCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Customer", request.Id);

        customer.ChangeStatus(request.Status, request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        var reveal = await SensitiveAccess.CanRevealAsync(access, currentUser, cancellationToken);
        return customer.ToDto(reveal);
    }
}

internal static class CustomerNumbers
{
    public static async Task<string> NextAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        var last = await db.Set<Customer>()
            .IgnoreQueryFilters()
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 4 } && int.TryParse(last.AsSpan(4), out var parsed)) next = parsed + 1;
        return $"CUS-{next:000000}";
    }
}

internal static class SensitiveAccess
{
    public static async Task<bool> CanRevealAsync(
        IAccessService access,
        ICurrentUser currentUser,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) return false;
        return await access.HasPermissionAsync(currentUser.UserId.Value, "customers.sensitive.read", cancellationToken);
    }
}
