using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Features.Auth;
using Rems.Core.Persistence;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core.Features.Me;

public sealed record MeDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Permissions,
    BrandingDto Profile);

public sealed record NavigationItemDto(string Code, string ShortCode, string Name, string Icon, string Route, int SortOrder);

public sealed record GetMeQuery : IQuery<MeDto>;

internal sealed class GetMeHandler(IApplicationDbContext db, ICurrentUser currentUser, IAccessService accessService)
    : IQueryHandler<GetMeQuery, MeDto>
{
    public async Task<MeDto> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) throw new UnauthorizedException();

        var user = await db.Set<AppUser>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId.Value, cancellationToken)
            ?? throw new NotFoundException("User", currentUser.UserId.Value);

        var snapshot = await accessService.GetSnapshotAsync(user.Id, cancellationToken);
        var branding = await Features.Auth.BrandingQuery.GetAsync(db, cancellationToken);

        return new MeDto(user.Id, user.Email, user.DisplayName, user.JobTitle, user.IsSystemAdmin,
            snapshot.Roles.ToArray(), snapshot.Modules.ToArray(), snapshot.Permissions.ToArray(), branding);
    }
}

public sealed record GetNavigationQuery : IQuery<IReadOnlyList<NavigationItemDto>>;

internal sealed class GetNavigationHandler(IApplicationDbContext db, ICurrentUser currentUser, IAccessService accessService)
    : IQueryHandler<GetNavigationQuery, IReadOnlyList<NavigationItemDto>>
{
    public async Task<IReadOnlyList<NavigationItemDto>> Handle(GetNavigationQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) throw new UnauthorizedException();

        var snapshot = await accessService.GetSnapshotAsync(currentUser.UserId.Value, cancellationToken);

        var modules = await db.Set<ModuleDefinition>().AsNoTracking()
            .Where(m => m.IsEnabled)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(cancellationToken);

        return modules
            .Where(m => snapshot.HasModule(m.Code))
            .Select(m => new NavigationItemDto(m.Code, m.ShortCode, m.Name, m.Icon, m.Route, m.SortOrder))
            .ToArray();
    }
}
