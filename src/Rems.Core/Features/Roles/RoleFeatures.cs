using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core.Features.Roles;

public sealed record RoleDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    bool IsSystem,
    bool IsActive,
    int UserCount,
    int PermissionCount,
    IReadOnlyList<string> Modules);

public sealed record ModuleDto(string Code, string ShortCode, string Name, string Description, string Icon, string Route, int SortOrder, bool IsCore);

public sealed record PermissionDto(string Code, string ModuleCode, string Resource, string Action, string Description);

public sealed record ListRolesQuery : IQuery<IReadOnlyList<RoleDto>>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.roles.read";
}

internal sealed class ListRolesHandler(IApplicationDbContext db) : IQueryHandler<ListRolesQuery, IReadOnlyList<RoleDto>>
{
    public async Task<IReadOnlyList<RoleDto>> Handle(ListRolesQuery request, CancellationToken cancellationToken)
    {
        return await db.Set<AppRole>().AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Code, r.Name, r.Description, r.IsSystem, r.IsActive,
                r.Users.Count, r.Permissions.Count, r.Modules.Select(m => m.ModuleCode).ToArray()))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateRoleCommand(
    string Code,
    string Name,
    string Description,
    IReadOnlyList<string> ModuleCodes,
    IReadOnlyList<string> PermissionCodes) : ICommand<RoleDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.roles.create";
}

internal sealed class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(60).Matches("^[A-Z0-9_]+$")
            .WithMessage("Role code must be upper-case letters, digits or underscores.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

internal sealed class CreateRoleHandler(IApplicationDbContext db) : ICommandHandler<CreateRoleCommand, RoleDto>
{
    public async Task<RoleDto> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var duplicate = await db.Set<AppRole>().AnyAsync(r => r.Code == code || r.Name == request.Name, cancellationToken);
        if (duplicate) throw new ConflictException("A role with the same code or name already exists.");

        var role = new AppRole
        {
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            IsSystem = false,
            IsActive = true
        };

        foreach (var module in request.ModuleCodes.Distinct(StringComparer.OrdinalIgnoreCase))
            role.Modules.Add(new RoleModule { RoleId = role.Id, ModuleCode = module });

        foreach (var permission in request.PermissionCodes.Distinct(StringComparer.OrdinalIgnoreCase))
            role.Permissions.Add(new RolePermission { RoleId = role.Id, PermissionCode = permission });

        db.Set<AppRole>().Add(role);
        await db.SaveChangesAsync(cancellationToken);

        return new RoleDto(role.Id, role.Code, role.Name, role.Description, role.IsSystem, role.IsActive, 0,
            role.Permissions.Count, role.Modules.Select(m => m.ModuleCode).ToArray());
    }
}

public sealed record ListModulesQuery : IQuery<IReadOnlyList<ModuleDto>>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.modules.read";
}

internal sealed class ListModulesHandler(IApplicationDbContext db) : IQueryHandler<ListModulesQuery, IReadOnlyList<ModuleDto>>
{
    public async Task<IReadOnlyList<ModuleDto>> Handle(ListModulesQuery request, CancellationToken cancellationToken)
    {
        return await db.Set<ModuleDefinition>().AsNoTracking()
            .OrderBy(m => m.SortOrder)
            .Select(m => new ModuleDto(m.Code, m.ShortCode, m.Name, m.Description, m.Icon, m.Route, m.SortOrder, m.IsCore))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ListPermissionsQuery : IQuery<IReadOnlyList<PermissionDto>>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.permissions.read";
}

internal sealed class ListPermissionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListPermissionsQuery, IReadOnlyList<PermissionDto>>
{
    public async Task<IReadOnlyList<PermissionDto>> Handle(ListPermissionsQuery request, CancellationToken cancellationToken)
    {
        return await db.Set<PermissionDefinition>().AsNoTracking()
            .OrderBy(p => p.ModuleCode).ThenBy(p => p.Resource).ThenBy(p => p.Action)
            .Select(p => new PermissionDto(p.Code, p.ModuleCode, p.Resource, p.Action, p.Description))
            .ToListAsync(cancellationToken);
    }
}
