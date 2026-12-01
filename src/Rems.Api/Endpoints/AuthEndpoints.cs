using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Rems.Core.Domain;
using Rems.Core.Features.Auth;
using Rems.Core.Persistence;
using Rems.SharedKernel.Messaging;

namespace Rems.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Authentication");

        group.MapPost("/login", async (LoginRequest request, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(request, ct)))
            .AllowAnonymous()
            .WithName("Login");

        group.MapGet("/branding", async (IApplicationDbContext db, CancellationToken ct) =>
            {
                var profile = await db.Set<AppProfile>().AsNoTracking().FirstOrDefaultAsync(ct) ?? new AppProfile();
                return Results.Ok(new BrandingDto(profile.ProductName, profile.ProductShortName, profile.Tagline,
                    profile.PrimaryColor, profile.AccentColor, profile.LogoUrl, profile.SupportEmail));
            })
            .AllowAnonymous()
            .WithName("Branding");

        return app;
    }
}
