using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Procurement.Domain;
using Rems.Modules.Procurement.Features.Shared;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Procurement.Features.Vendors;

public sealed record VendorDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string Status,
    string? Email,
    string? Phone,
    string? ContactName,
    string? TaxId,
    string? Address,
    string? Notes,
    int OrderCount,
    decimal CommittedSpend,
    DateTimeOffset? CreatedAt);

public sealed record VendorListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string Status,
    string? Email,
    string? Phone,
    int OrderCount,
    decimal CommittedSpend);

public sealed record VendorOptionDto(Guid Id, string Number, string Name, string Status);

public sealed record ListVendorsQuery(
    string? Search,
    VendorStatus? Status,
    VendorCategory? Category,
    PageRequest Page) : IQuery<PagedResult<VendorListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.vendors.read";
}

internal sealed class ListVendorsHandler(IApplicationDbContext db)
    : IQueryHandler<ListVendorsQuery, PagedResult<VendorListItemDto>>
{
    public async Task<PagedResult<VendorListItemDto>> Handle(
        ListVendorsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Vendor>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(v => v.Status == request.Status.Value);
        if (request.Category.HasValue) query = query.Where(v => v.Category == request.Category.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(v => v.Number.Contains(term) || v.Name.Contains(term)
                || (v.Email != null && v.Email.Contains(term))
                || (v.ContactName != null && v.ContactName.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var vendors = await query
            .OrderBy(v => v.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var ids = vendors.Select(v => v.Id).ToArray();
        var aggregates = await db.Set<PurchaseOrder>().AsNoTracking()
            .Where(o => ids.Contains(o.VendorId) && o.Status == PurchaseOrderLifecycle.Issued)
            .GroupBy(o => o.VendorId)
            .Select(g => new { VendorId = g.Key, Count = g.Count(), Spend = g.Sum(x => x.Total) })
            .ToDictionaryAsync(x => x.VendorId, cancellationToken);

        return new PagedResult<VendorListItemDto>(
            vendors.Select(v =>
            {
                aggregates.TryGetValue(v.Id, out var aggregate);
                return new VendorListItemDto(
                    v.Id,
                    v.Number,
                    v.Name,
                    v.Category.ToString(),
                    v.Status.ToString(),
                    v.Email,
                    v.Phone,
                    aggregate?.Count ?? 0,
                    PurchaseOrder.Round(aggregate?.Spend ?? 0m));
            }).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetVendorQuery(Guid Id) : IQuery<VendorDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.vendors.read";
}

internal sealed class GetVendorHandler(IApplicationDbContext db)
    : IQueryHandler<GetVendorQuery, VendorDto>
{
    public async Task<VendorDto> Handle(GetVendorQuery request, CancellationToken cancellationToken)
    {
        var vendor = await db.Set<Vendor>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Vendor", request.Id);

        var aggregate = await db.Set<PurchaseOrder>().AsNoTracking()
            .Where(o => o.VendorId == vendor.Id && o.Status == PurchaseOrderLifecycle.Issued)
            .GroupBy(o => o.VendorId)
            .Select(g => new { Count = g.Count(), Spend = g.Sum(x => x.Total) })
            .FirstOrDefaultAsync(cancellationToken);

        return new VendorDto(
            vendor.Id,
            vendor.Number,
            vendor.Name,
            vendor.Category.ToString(),
            vendor.Status.ToString(),
            vendor.Email,
            vendor.Phone,
            vendor.ContactName,
            vendor.TaxId,
            vendor.Address,
            vendor.Notes,
            aggregate?.Count ?? 0,
            PurchaseOrder.Round(aggregate?.Spend ?? 0m),
            vendor.CreatedAt);
    }
}

public sealed record VendorOptionsQuery(string? Search, int Limit)
    : IQuery<IReadOnlyList<VendorOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.vendors.read";
}

internal sealed class VendorOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<VendorOptionsQuery, IReadOnlyList<VendorOptionDto>>
{
    public async Task<IReadOnlyList<VendorOptionDto>> Handle(
        VendorOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = db.Set<Vendor>().AsNoTracking()
            .Where(v => v.Status == VendorStatus.Active);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(v => v.Number.Contains(term) || v.Name.Contains(term));
        }

        return await query
            .OrderBy(v => v.Name)
            .Take(Math.Clamp(request.Limit, 1, 200))
            .Select(v => new VendorOptionDto(v.Id, v.Number, v.Name, v.Status.ToString()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateVendorCommand(
    string Name,
    VendorCategory Category,
    string? Email,
    string? Phone,
    string? ContactName,
    string? TaxId,
    string? Address,
    string? Notes) : ICommand<VendorDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.vendors.create";
}

internal sealed class CreateVendorValidator : AbstractValidator<CreateVendorCommand>
{
    public CreateVendorValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.ContactName).MaximumLength(120);
        RuleFor(x => x.TaxId).MaximumLength(60);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class CreateVendorHandler(IApplicationDbContext db)
    : ICommandHandler<CreateVendorCommand, VendorDto>
{
    public async Task<VendorDto> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        var number = await ProcurementNumbers.NextVendorAsync(db, cancellationToken);
        var vendor = Vendor.Create(
            number,
            request.Name,
            request.Category,
            request.Email,
            request.Phone,
            request.ContactName,
            request.TaxId,
            request.Address,
            request.Notes);

        db.Set<Vendor>().Add(vendor);
        await db.SaveChangesAsync(cancellationToken);

        return new VendorDto(
            vendor.Id,
            vendor.Number,
            vendor.Name,
            vendor.Category.ToString(),
            vendor.Status.ToString(),
            vendor.Email,
            vendor.Phone,
            vendor.ContactName,
            vendor.TaxId,
            vendor.Address,
            vendor.Notes,
            0,
            0m,
            vendor.CreatedAt);
    }
}

public sealed record UpdateVendorCommand(
    Guid Id,
    string Name,
    VendorCategory Category,
    VendorStatus Status,
    string? Email,
    string? Phone,
    string? ContactName,
    string? TaxId,
    string? Address,
    string? Notes) : ICommand<VendorDto>, ISecuredRequest
{
    public string? RequiredModule => "procurement";
    public string? RequiredPermission => "procurement.vendors.update";
}

internal sealed class UpdateVendorValidator : AbstractValidator<UpdateVendorCommand>
{
    public UpdateVendorValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.ContactName).MaximumLength(120);
        RuleFor(x => x.TaxId).MaximumLength(60);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

internal sealed class UpdateVendorHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateVendorCommand, VendorDto>
{
    public async Task<VendorDto> Handle(UpdateVendorCommand request, CancellationToken cancellationToken)
    {
        var vendor = await db.Set<Vendor>().FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Vendor", request.Id);

        vendor.Update(
            request.Name,
            request.Category,
            request.Status,
            request.Email,
            request.Phone,
            request.ContactName,
            request.TaxId,
            request.Address,
            request.Notes);

        await db.SaveChangesAsync(cancellationToken);

        var aggregate = await db.Set<PurchaseOrder>().AsNoTracking()
            .Where(o => o.VendorId == vendor.Id && o.Status == PurchaseOrderLifecycle.Issued)
            .GroupBy(o => o.VendorId)
            .Select(g => new { Count = g.Count(), Spend = g.Sum(x => x.Total) })
            .FirstOrDefaultAsync(cancellationToken);

        return new VendorDto(
            vendor.Id,
            vendor.Number,
            vendor.Name,
            vendor.Category.ToString(),
            vendor.Status.ToString(),
            vendor.Email,
            vendor.Phone,
            vendor.ContactName,
            vendor.TaxId,
            vendor.Address,
            vendor.Notes,
            aggregate?.Count ?? 0,
            PurchaseOrder.Round(aggregate?.Spend ?? 0m),
            vendor.CreatedAt);
    }
}
