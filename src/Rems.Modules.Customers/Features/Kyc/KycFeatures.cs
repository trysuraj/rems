using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Customers.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Customers.Features.Kyc;

public sealed record KycDocumentDto(
    Guid Id,
    Guid CustomerId,
    string DocumentType,
    string Status,
    string? Reference,
    string? FileName,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    Guid? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? RejectionReason,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record AddKycDocumentCommand(
    Guid CustomerId,
    KycDocumentType DocumentType,
    string? Reference,
    string? FileName,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    string? Notes) : ICommand<KycDocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.kyc.create";
}

internal sealed class AddKycDocumentValidator : AbstractValidator<AddKycDocumentCommand>
{
    public AddKycDocumentValidator()
    {
        RuleFor(x => x.Reference).MaximumLength(120);
        RuleFor(x => x.FileName).MaximumLength(260);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class AddKycDocumentHandler(IApplicationDbContext db)
    : ICommandHandler<AddKycDocumentCommand, KycDocumentDto>
{
    public async Task<KycDocumentDto> Handle(AddKycDocumentCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>()
            .Include(c => c.KycDocuments)
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundException("Customer", request.CustomerId);

        var document = customer.AddKycDocument(
            request.DocumentType,
            request.Reference,
            request.FileName,
            request.IssuedAt,
            request.ExpiresAt,
            request.Notes);

        await db.SaveChangesAsync(cancellationToken);
        return document.ToDto();
    }
}

public sealed record VerifyKycDocumentCommand(Guid CustomerId, Guid DocumentId)
    : ICommand<KycDocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.kyc.verify";
}

internal sealed class VerifyKycDocumentHandler(IApplicationDbContext db, ICurrentUser currentUser, IClock clock)
    : ICommandHandler<VerifyKycDocumentCommand, KycDocumentDto>
{
    public async Task<KycDocumentDto> Handle(VerifyKycDocumentCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>()
            .Include(c => c.KycDocuments)
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundException("Customer", request.CustomerId);

        customer.VerifyKycDocument(request.DocumentId, currentUser.UserId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var document = customer.KycDocuments.First(d => d.Id == request.DocumentId);
        return document.ToDto();
    }
}

public sealed record RejectKycDocumentCommand(Guid CustomerId, Guid DocumentId, string Reason)
    : ICommand<KycDocumentDto>, ISecuredRequest
{
    public string? RequiredModule => "customers";
    public string? RequiredPermission => "customers.kyc.verify";
}

internal sealed class RejectKycDocumentValidator : AbstractValidator<RejectKycDocumentCommand>
{
    public RejectKycDocumentValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class RejectKycDocumentHandler(IApplicationDbContext db, ICurrentUser currentUser, IClock clock)
    : ICommandHandler<RejectKycDocumentCommand, KycDocumentDto>
{
    public async Task<KycDocumentDto> Handle(RejectKycDocumentCommand request, CancellationToken cancellationToken)
    {
        var customer = await db.Set<Customer>()
            .Include(c => c.KycDocuments)
            .FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundException("Customer", request.CustomerId);

        customer.RejectKycDocument(request.DocumentId, request.Reason, currentUser.UserId, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var document = customer.KycDocuments.First(d => d.Id == request.DocumentId);
        return document.ToDto();
    }
}

internal static class KycMapping
{
    public static KycDocumentDto ToDto(this KycDocument document) => new(
        document.Id,
        document.CustomerId,
        document.DocumentType.ToString(),
        document.Status.ToString(),
        document.Reference,
        document.FileName,
        document.IssuedAt,
        document.ExpiresAt,
        document.VerifiedBy,
        document.VerifiedAt,
        document.RejectionReason,
        document.Notes,
        document.CreatedAt);
}
