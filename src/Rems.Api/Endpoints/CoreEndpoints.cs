using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Rems.Api.Security;
using Rems.Core.Access;
using Rems.Core.Features.Audit;
using Rems.Core.Features.Me;
using Rems.Core.Features.Roles;
using Rems.Core.Features.Settings;
using Rems.Core.Features.Users;
using Rems.Core.Persistence;
using Rems.Modules.Crm.Domain;
using Rems.Modules.Customers.Domain;
using Rems.Modules.Properties.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Api.Endpoints;

public static class CoreEndpoints
{
    public static IEndpointRouteBuilder MapCoreEndpoints(this IEndpointRouteBuilder app)
    {
        var core = app.MapGroup("/api/v1/core").WithTags("Core").RequireAuthorization();

        core.MapGet("/me", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetMeQuery(), ct)))
            .WithName("GetMe");

        core.MapGet("/me/navigation", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetNavigationQuery(), ct)))
            .WithName("GetNavigation");

        core.MapGet("/dashboard", GetDashboardAsync).WithName("GetDashboard");

        MapUsers(core);
        MapRoles(core);
        MapSettings(core);
        MapAudit(core);

        return app;
    }

    private static void MapUsers(RouteGroupBuilder core)
    {
        var users = core.MapGroup("/users");

        users.MapGet("", async (string? search, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListUsersQuery(search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .RequireModule("core").RequirePermission("core.users.read")
            .WithName("ListUsers");

        users.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetUserQuery(id), ct)))
            .RequireModule("core").RequirePermission("core.users.read")
            .WithName("GetUser");

        users.MapPost("", async (CreateUserCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/core/users/{created.Id}", created);
            })
            .RequireModule("core").RequirePermission("core.users.create")
            .WithName("CreateUser");

        users.MapPut("/{id:guid}/access", async (Guid id, UpdateAccessBody body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new UpdateUserAccessCommand(id, body.RoleCodes, body.ModuleCodes, body.DirectPermissions), ct)))
            .RequireModule("core").RequirePermission("core.users.assign-module")
            .WithName("UpdateUserAccess");
    }

    private static void MapRoles(RouteGroupBuilder core)
    {
        var roles = core.MapGroup("/roles");

        roles.MapGet("", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListRolesQuery(), ct)))
            .RequireModule("core").RequirePermission("core.roles.read")
            .WithName("ListRoles");

        roles.MapPost("", async (CreateRoleCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/core/roles/{created.Id}", created);
            })
            .RequireModule("core").RequirePermission("core.roles.create")
            .WithName("CreateRole");

        core.MapGet("/modules", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListModulesQuery(), ct)))
            .RequireModule("core").RequirePermission("core.modules.read")
            .WithName("ListModules");

        core.MapGet("/permissions", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListPermissionsQuery(), ct)))
            .RequireModule("core").RequirePermission("core.permissions.read")
            .WithName("ListPermissions");
    }

    private static void MapSettings(RouteGroupBuilder core)
    {
        var settings = core.MapGroup("/settings");

        settings.MapGet("/profile", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetProfileQuery(), ct)))
            .RequireModule("core").RequirePermission("core.settings.read")
            .WithName("GetProfile");

        settings.MapPut("/profile", async (UpdateProfileCommand command, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(command, ct)))
            .RequireModule("core").RequirePermission("core.settings.configure")
            .WithName("UpdateProfile");
    }

    private static void MapAudit(RouteGroupBuilder core)
    {
        var audit = core.MapGroup("/audit");

        audit.MapGet("", async (string? entity, string? action, string? module, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListAuditQuery(entity, action, module, search, new PageRequest(page ?? 1, pageSize ?? 25)), ct)))
            .RequireModule("core").RequirePermission("core.audit.read")
            .WithName("ListAudit");

        audit.MapGet("/verify", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new VerifyAuditQuery(), ct)))
            .RequireModule("core").RequirePermission("core.audit.verify")
            .WithName("VerifyAudit");
    }

    private static async Task<IResult> GetDashboardAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        IAccessService access,
        IClock clock,
        CancellationToken ct)
    {
        if (currentUser.UserId is null)
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Authentication required");

        var snapshot = await access.GetSnapshotAsync(currentUser.UserId.Value, ct);

        var developments = 0;
        var plots = 0;
        var available = 0;
        var reserved = 0;
        var sold = 0;
        var activeReservations = 0;
        var plotsByStatus = new List<ChartPointDto>();

        if (snapshot.HasModule("properties"))
        {
            developments = await db.Set<Development>().CountAsync(ct);
            plots = await db.Set<Plot>().CountAsync(ct);
            available = await db.Set<Plot>().CountAsync(p => p.Status == PlotStatus.Available, ct);
            reserved = await db.Set<Plot>().CountAsync(p => p.Status == PlotStatus.Reserved, ct);
            sold = await db.Set<Plot>().CountAsync(p => p.Status == PlotStatus.Sold, ct);
            var now = clock.UtcNow;
            activeReservations = await db.Set<Reservation>()
                .CountAsync(r => r.Status == ReservationStatus.Active && r.ExpiresAt > now, ct);

            plotsByStatus = await db.Set<Plot>().AsNoTracking()
                .GroupBy(p => p.Status)
                .Select(g => new ChartPointDto(g.Key.ToString(), g.Count()))
                .ToListAsync(ct);
        }

        var leads = 0;
        var openLeads = 0;
        var wonLeads = 0;
        decimal pipelineValue = 0;
        var leadsByStatus = new List<ChartPointDto>();

        if (snapshot.HasModule("crm"))
        {
            leads = await db.Set<Lead>().CountAsync(ct);
            openLeads = await db.Set<Lead>().CountAsync(l =>
                l.Status != LeadStatus.Won && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Merged, ct);
            wonLeads = await db.Set<Lead>().CountAsync(l => l.Status == LeadStatus.Won, ct);
            pipelineValue = await db.Set<Opportunity>()
                .Where(o => o.Stage != "Won" && o.Stage != "Lost")
                .SumAsync(o => (decimal?)o.Amount, ct) ?? 0m;

            leadsByStatus = await db.Set<Lead>().AsNoTracking()
                .GroupBy(l => l.Status)
                .Select(g => new ChartPointDto(g.Key.ToString(), g.Count()))
                .ToListAsync(ct);
        }

        var customers = 0;
        var activeCustomers = 0;
        var pendingKyc = 0;

        if (snapshot.HasModule("customers"))
        {
            customers = await db.Set<Customer>().CountAsync(ct);
            activeCustomers = await db.Set<Customer>().CountAsync(c => c.Status == CustomerStatus.Active, ct);
            pendingKyc = await db.Set<Customer>().CountAsync(c =>
                c.KycStatus == KycStatus.Pending || c.KycStatus == KycStatus.NotStarted, ct);
        }

        return Results.Ok(new DashboardDto(developments, plots, available, reserved, sold, activeReservations,
            leads, openLeads, wonLeads, pipelineValue, plotsByStatus, leadsByStatus,
            customers, activeCustomers, pendingKyc));
    }

    public sealed record UpdateAccessBody(
        IReadOnlyList<string> RoleCodes,
        IReadOnlyList<string> ModuleCodes,
        IReadOnlyList<PermissionGrantDto> DirectPermissions);
}

public sealed record ChartPointDto(string Label, int Value);

public sealed record DashboardDto(
    int Developments,
    int Plots,
    int AvailablePlots,
    int ReservedPlots,
    int SoldPlots,
    int ActiveReservations,
    int Leads,
    int OpenLeads,
    int WonLeads,
    decimal PipelineValue,
    IReadOnlyList<ChartPointDto> PlotsByStatus,
    IReadOnlyList<ChartPointDto> LeadsByStatus,
    int Customers = 0,
    int ActiveCustomers = 0,
    int PendingKyc = 0);
