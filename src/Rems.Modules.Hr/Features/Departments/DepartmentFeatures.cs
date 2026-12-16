using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr.Features.Departments;

public sealed record DepartmentOptionDto(Guid Id, string Code, string Name);

public sealed record DepartmentDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    int EmployeeCount);

public sealed record ListDepartmentsQuery(
    string? Search,
    bool? Active,
    PageRequest Page) : IQuery<PagedResult<DepartmentDto>>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.departments.read";
}

internal sealed class ListDepartmentsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDepartmentsQuery, PagedResult<DepartmentDto>>
{
    public async Task<PagedResult<DepartmentDto>> Handle(
        ListDepartmentsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Department>().AsNoTracking();

        if (request.Active.HasValue) query = query.Where(d => d.IsActive == request.Active.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(d => d.Code.Contains(term) || d.Name.Contains(term)
                || (d.Description != null && d.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var departments = await query
            .OrderByDescending(d => d.IsActive)
            .ThenBy(d => d.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var ids = departments.Select(d => d.Id).ToArray();
        var counts = ids.Length == 0
            ? new Dictionary<Guid, int>()
            : await db.Set<Employee>().AsNoTracking()
                .Where(e => ids.Contains(e.DepartmentId))
                .GroupBy(e => e.DepartmentId)
                .Select(g => new { DepartmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DepartmentId, x => x.Count, cancellationToken);

        return new PagedResult<DepartmentDto>(
            departments.Select(d => new DepartmentDto(
                d.Id,
                d.Code,
                d.Name,
                d.Description,
                d.IsActive,
                counts.TryGetValue(d.Id, out var count) ? count : 0)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record ListDepartmentOptionsQuery : IQuery<IReadOnlyList<DepartmentOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.departments.read";
}

internal sealed class ListDepartmentOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListDepartmentOptionsQuery, IReadOnlyList<DepartmentOptionDto>>
{
    public async Task<IReadOnlyList<DepartmentOptionDto>> Handle(
        ListDepartmentOptionsQuery request,
        CancellationToken cancellationToken) =>
        await db.Set<Department>().AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentOptionDto(d.Id, d.Code, d.Name))
            .ToListAsync(cancellationToken);
}

public sealed record CreateDepartmentCommand(string Code, string Name, string? Description)
    : ICommand<DepartmentDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.departments.create";
}

internal sealed class CreateDepartmentValidator : AbstractValidator<CreateDepartmentCommand>
{
    public CreateDepartmentValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(16);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(400);
    }
}

internal sealed class CreateDepartmentHandler(IApplicationDbContext db)
    : ICommandHandler<CreateDepartmentCommand, DepartmentDto>
{
    public async Task<DepartmentDto> Handle(
        CreateDepartmentCommand request,
        CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Set<Department>().AnyAsync(d => d.Code == code, cancellationToken))
            throw new DomainException("hr.department.code.duplicate",
                $"A department with code {code} already exists.");

        var department = Department.Create(code, request.Name, request.Description);
        db.Set<Department>().Add(department);
        await db.SaveChangesAsync(cancellationToken);

        return new DepartmentDto(department.Id, department.Code, department.Name,
            department.Description, department.IsActive, 0);
    }
}

public sealed record UpdateDepartmentCommand(Guid Id, string Name, string? Description, bool IsActive)
    : ICommand<DepartmentDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.departments.update";
}

internal sealed class UpdateDepartmentValidator : AbstractValidator<UpdateDepartmentCommand>
{
    public UpdateDepartmentValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(400);
    }
}

internal sealed class UpdateDepartmentHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateDepartmentCommand, DepartmentDto>
{
    public async Task<DepartmentDto> Handle(
        UpdateDepartmentCommand request,
        CancellationToken cancellationToken)
    {
        var department = await db.Set<Department>()
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Department", request.Id);

        if (!request.IsActive)
        {
            var active = await db.Set<Employee>().CountAsync(
                e => e.DepartmentId == department.Id && e.Status != EmployeeStatus.Exited,
                cancellationToken);
            if (active > 0)
                throw new DomainException("hr.department.in_use",
                    "Move or exit the department's employees before deactivating it.");
        }

        department.Update(request.Name, request.Description, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);

        var count = await db.Set<Employee>().CountAsync(
            e => e.DepartmentId == department.Id, cancellationToken);

        return new DepartmentDto(department.Id, department.Code, department.Name,
            department.Description, department.IsActive, count);
    }
}
