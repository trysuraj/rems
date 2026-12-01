using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core.Features.Auth;

public sealed record LoginRequest(string Email, string Password) : IRequest<LoginResponse>;

public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    Guid UserId,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Permissions,
    BrandingDto Branding);

public sealed record BrandingDto(
    string ProductName,
    string ProductShortName,
    string Tagline,
    string PrimaryColor,
    string AccentColor,
    string? LogoUrl,
    string? SupportEmail);

public sealed class LoginHandler(
    IApplicationDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    ITokenService tokenService,
    IAccessService accessService,
    IClock clock)
    : IRequestHandler<LoginRequest, LoginResponse>
{
    public async Task<LoginResponse> Handle(LoginRequest request, CancellationToken cancellationToken)
    {
        var normalized = AppUser.Normalize(request.Email);
        var user = await db.Set<AppUser>().FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);

        if (user is null)
            throw new UnauthorizedException("Email or password is incorrect.");
        if (!user.IsActive)
            throw new ForbiddenException("This account has been disabled.");

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            throw new UnauthorizedException("Email or password is incorrect.");

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        user.RegisterSuccessfulLogin(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        var snapshot = await accessService.GetSnapshotAsync(user.Id, cancellationToken);
        var token = tokenService.Create(new TokenRequest(user, snapshot.Roles, snapshot.Modules.ToArray(), snapshot.Permissions.ToArray()));
        var branding = await BrandingQuery.GetAsync(db, cancellationToken);

        return new LoginResponse(token.AccessToken, token.ExpiresAt, user.Id, user.Email, user.DisplayName,
            user.JobTitle, user.IsSystemAdmin, snapshot.Roles.ToArray(), snapshot.Modules.ToArray(),
            snapshot.Permissions.ToArray(), branding);
    }
}

internal static class BrandingQuery
{
    public static async Task<BrandingDto> GetAsync(IApplicationDbContext db, CancellationToken ct)
    {
        var profile = await db.Set<AppProfile>().AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new AppProfile();

        return new BrandingDto(profile.ProductName, profile.ProductShortName, profile.Tagline,
            profile.PrimaryColor, profile.AccentColor, profile.LogoUrl, profile.SupportEmail);
    }
}
