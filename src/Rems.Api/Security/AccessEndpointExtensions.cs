using Microsoft.AspNetCore.Mvc;
using Rems.Core.Access;
using Rems.SharedKernel.Abstractions;

namespace Rems.Api.Security;

/// <summary>
/// HTTP-boundary mirror of the dispatcher authorization behaviour. The server checks the
/// module assignment and permission on every request, so hiding a module in the UI is never
/// the only protection.
/// </summary>
internal sealed class ModuleAccessFilter(string moduleCode) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (!currentUser.IsAuthenticated || currentUser.UserId is null)
            return Unauthorized();

        var access = context.HttpContext.RequestServices.GetRequiredService<IAccessService>();
        if (!await access.HasModuleAsync(currentUser.UserId.Value, moduleCode, context.HttpContext.RequestAborted))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Module not assigned",
                detail: $"This account has not been assigned the '{moduleCode}' module.");
        }

        return await next(context);
    }

    private static IResult Unauthorized() => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "Authentication required",
        detail: "Sign in to continue.");
}

internal sealed class PermissionFilter(string permissionCode) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (!currentUser.IsAuthenticated || currentUser.UserId is null)
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "Authentication required", detail: "Sign in to continue.");

        var access = context.HttpContext.RequestServices.GetRequiredService<IAccessService>();
        if (!await access.HasPermissionAsync(currentUser.UserId.Value, permissionCode, context.HttpContext.RequestAborted))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Permission required",
                detail: $"This action requires the '{permissionCode}' permission.");
        }

        return await next(context);
    }
}

public static class AccessEndpointExtensions
{
    public static RouteHandlerBuilder RequireModule(this RouteHandlerBuilder builder, string moduleCode) =>
        builder.AddEndpointFilter(new ModuleAccessFilter(moduleCode));

    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string permissionCode) =>
        builder.AddEndpointFilter(new PermissionFilter(permissionCode));
}
