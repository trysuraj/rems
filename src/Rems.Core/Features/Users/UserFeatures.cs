using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Core.Features.Users;

public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsActive,
    bool IsSystemAdmin,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules);

public sealed record UserDetailDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    string? PhoneNumber,
    bool IsActive,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<PermissionGrantDto> DirectPermissions);

public sealed record PermissionGrantDto(string PermissionCode, string Effect, DateTimeOffset? ExpiresAt, string? Reason);

public sealed record ListUsersQuery(string? Search, PageRequest Page)
    : IQuery<PagedResult<UserSummaryDto>>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.users.read";
}

internal sealed class ListUsersHandler(IApplicationDbContext db)
    : IQueryHandler<ListUsersQuery, PagedResult<UserSummaryDto>>
{
    public async Task<PagedResult<UserSummaryDto>> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<AppUser>().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(u => u.Email.Contains(term) || u.DisplayName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(u => u.DisplayName)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .Select(u => new UserSummaryDto(
                u.Id, u.Email, u.DisplayName, u.JobTitle, u.IsActive, u.IsSystemAdmin, u.LastLoginAt,
                u.Roles.Select(r => r.Role!.Code).ToArray(),
                u.ModuleAccess.Where(m => m.Effect == AccessEffect.Allow).Select(m => m.ModuleCode).ToArray()))
            .ToListAsync(cancellationToken);

        return new PagedResult<UserSummaryDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetUserQuery(Guid Id) : IQuery<UserDetailDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.users.read";
}

internal sealed class GetUserHandler(IApplicationDbContext db) : IQueryHandler<GetUserQuery, UserDetailDto>
{
    public async Task<UserDetailDto> Handle(GetUserQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Set<AppUser>().AsNoTracking()
            .Include(u => u.Roles).ThenInclude(r => r.Role)
            .Include(u => u.ModuleAccess)
            .Include(u => u.Permissions)
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("User", request.Id);

        return new UserDetailDto(user.Id, user.Email, user.DisplayName, user.JobTitle, user.PhoneNumber,
            user.IsActive, user.IsSystemAdmin,
            user.Roles.Select(r => r.Role!.Code).ToArray(),
            user.ModuleAccess.Where(m => m.Effect == AccessEffect.Allow).Select(m => m.ModuleCode).ToArray(),
            user.Permissions.Select(p => new PermissionGrantDto(p.PermissionCode, p.Effect.ToString(), p.ExpiresAt, p.Reason)).ToArray());
    }
}

public sealed record CreateUserCommand(
    string Email,
    string DisplayName,
    string? JobTitle,
    string? PhoneNumber,
    string Password,
    bool IsActive,
    IReadOnlyList<string> RoleCodes,
    IReadOnlyList<string> ModuleCodes,
    IReadOnlyList<PermissionGrantDto> DirectPermissions) : ICommand<UserDetailDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.users.create";
}

internal sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.JobTitle).MaximumLength(120);
        RuleFor(x => x.PhoneNumber).MaximumLength(40);
    }
}

internal sealed class CreateUserHandler(IApplicationDbContext db, IPasswordHasher<AppUser> passwordHasher, IAccessService accessService)
    : ICommandHandler<CreateUserCommand, UserDetailDto>
{
    public async Task<UserDetailDto> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var normalized = AppUser.Normalize(request.Email);
        var duplicate = await db.Set<AppUser>().AnyAsync(u => u.NormalizedEmail == normalized, cancellationToken);
        if (duplicate) throw new ConflictException($"A user with email '{request.Email}' already exists.");

        var roles = await db.Set<AppRole>().Where(r => request.RoleCodes.Contains(r.Code)).ToListAsync(cancellationToken);
        if (roles.Count != request.RoleCodes.Distinct().Count())
            throw new DomainException("user.roles.invalid", "One or more role codes do not exist.");

        var user = new AppUser
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalized,
            DisplayName = request.DisplayName.Trim(),
            JobTitle = request.JobTitle,
            PhoneNumber = request.PhoneNumber,
            IsActive = request.IsActive,
            IsSystemAdmin = false
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        foreach (var role in roles)
        {
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        foreach (var module in request.ModuleCodes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            user.ModuleAccess.Add(new UserModuleAccess
            {
                UserId = user.Id, ModuleCode = module, Effect = AccessEffect.Allow, Reason = "Assigned at user creation"
            });
        }

        foreach (var grant in request.DirectPermissions)
        {
            user.Permissions.Add(new UserPermission
            {
                UserId = user.Id,
                PermissionCode = grant.PermissionCode,
                Effect = Enum.TryParse<AccessEffect>(grant.Effect, true, out var effect) ? effect : AccessEffect.Allow,
                ExpiresAt = grant.ExpiresAt,
                Reason = grant.Reason
            });
        }

        db.Set<AppUser>().Add(user);
        await db.SaveChangesAsync(cancellationToken);
        accessService.Invalidate(user.Id);

        return new UserDetailDto(user.Id, user.Email, user.DisplayName, user.JobTitle, user.PhoneNumber,
            user.IsActive, user.IsSystemAdmin, roles.Select(r => r.Code).ToArray(),
            request.ModuleCodes.ToArray(), request.DirectPermissions);
    }
}

public sealed record UpdateUserAccessCommand(
    Guid UserId,
    IReadOnlyList<string> RoleCodes,
    IReadOnlyList<string> ModuleCodes,
    IReadOnlyList<PermissionGrantDto> DirectPermissions) : ICommand<UserDetailDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.users.assign-module";
}

internal sealed class UpdateUserAccessHandler(IApplicationDbContext db, IAccessService accessService)
    : ICommandHandler<UpdateUserAccessCommand, UserDetailDto>
{
    public async Task<UserDetailDto> Handle(UpdateUserAccessCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Set<AppUser>()
            .Include(u => u.Roles)
            .Include(u => u.ModuleAccess)
            .Include(u => u.Permissions)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new NotFoundException("User", request.UserId);

        var roles = await db.Set<AppRole>().Where(r => request.RoleCodes.Contains(r.Code)).ToListAsync(cancellationToken);

        user.Roles.Clear();
        foreach (var role in roles)
        {
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        user.ModuleAccess.Clear();
        foreach (var module in request.ModuleCodes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            user.ModuleAccess.Add(new UserModuleAccess
            {
                UserId = user.Id, ModuleCode = module, Effect = AccessEffect.Allow, Reason = "Updated by administrator"
            });
        }

        user.Permissions.Clear();
        foreach (var grant in request.DirectPermissions)
        {
            user.Permissions.Add(new UserPermission
            {
                UserId = user.Id,
                PermissionCode = grant.PermissionCode,
                Effect = Enum.TryParse<AccessEffect>(grant.Effect, true, out var effect) ? effect : AccessEffect.Allow,
                ExpiresAt = grant.ExpiresAt,
                Reason = grant.Reason
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        accessService.Invalidate(user.Id);

        return new UserDetailDto(user.Id, user.Email, user.DisplayName, user.JobTitle, user.PhoneNumber,
            user.IsActive, user.IsSystemAdmin, roles.Select(r => r.Code).ToArray(),
            request.ModuleCodes.ToArray(), request.DirectPermissions);
    }
}
