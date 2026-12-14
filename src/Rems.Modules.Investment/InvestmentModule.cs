using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Investment.Domain;
using Rems.Modules.Investment.Features.Calls;
using Rems.Modules.Investment.Features.Commitments;
using Rems.Modules.Investment.Features.Distributions;
using Rems.Modules.Investment.Features.Investments;
using Rems.Modules.Investment.Features.Investors;
using Rems.Modules.Investment.Features.Reports;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Investment;

public static class InvestmentModule
{
    public const string Name = "investment";

    public static IServiceCollection AddInvestmentModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapInvestmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/investment").WithTags("Investment");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetInvestmentDashboardQuery(), ct)))
            .WithName("GetInvestmentDashboard");

        // ----- investors -------------------------------------------------------
        group.MapGet("/investors", async (string? search, string? type, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                InvestorType? investorType = null;
                if (!string.IsNullOrWhiteSpace(type)
                    && Enum.TryParse<InvestorType>(type, true, out var parsedType))
                    investorType = parsedType;

                InvestorStatus? investorStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<InvestorStatus>(status, true, out var parsedStatus))
                    investorStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListInvestorsQuery(
                    search, investorType, investorStatus,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListInvestors");

        group.MapGet("/investors/options", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new InvestorOptionsQuery(search, limit ?? 200), ct)))
            .WithName("ListInvestorOptions");

        group.MapGet("/investors/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetInvestorQuery(id), ct)))
            .WithName("GetInvestor");

        group.MapPost("/investors", async (CreateInvestorCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/investment/investors/{created.Id}", created);
            })
            .WithName("CreateInvestor");

        group.MapPut("/investors/{id:guid}", async (Guid id, UpdateInvestorCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateInvestor");

        // ----- investments -----------------------------------------------------
        group.MapGet("/investments", async (string? search, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                InvestmentStatus? investmentStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<InvestmentStatus>(status, true, out var parsedStatus))
                    investmentStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListInvestmentsQuery(
                    search, investmentStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListInvestments");

        group.MapGet("/investments/options", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new InvestmentOptionsQuery(search, limit ?? 200), ct)))
            .WithName("ListInvestmentOptions");

        group.MapGet("/investments/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetInvestmentQuery(id), ct)))
            .WithName("GetInvestment");

        group.MapPost("/investments", async (CreateInvestmentCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/investment/investments/{created.Id}", created);
            })
            .WithName("CreateInvestment");

        group.MapPut("/investments/{id:guid}", async (Guid id, UpdateInvestmentCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateInvestment");

        // ----- commitments -----------------------------------------------------
        group.MapGet("/commitments", async (string? search, Guid? investmentId, Guid? investorId,
                string? status, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                CommitmentStatus? commitmentStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<CommitmentStatus>(status, true, out var parsedStatus))
                    commitmentStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListCommitmentsQuery(
                    search, investmentId, investorId, commitmentStatus,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListCommitments");

        group.MapGet("/commitments/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCommitmentQuery(id), ct)))
            .WithName("GetCommitment");

        group.MapPost("/commitments", async (CreateCommitmentCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/investment/commitments/{created.Id}", created);
            })
            .WithName("CreateCommitment");

        group.MapPost("/commitments/{id:guid}/withdraw", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new WithdrawCommitmentCommand(id), ct)))
            .WithName("WithdrawCommitment");

        // ----- capital calls ---------------------------------------------------
        group.MapGet("/calls", async (string? search, Guid? investmentId, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                CallStatus? callStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<CallStatus>(status, true, out var parsedStatus))
                    callStatus = parsedStatus;

                return Results.Ok(await sender.Send(new ListCallsQuery(
                    search, investmentId, callStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListCapitalCalls");

        group.MapGet("/calls/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetCallQuery(id), ct)))
            .WithName("GetCapitalCall");

        group.MapPost("/calls", async (CreateCallCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/investment/calls/{created.Id}", created);
            })
            .WithName("CreateCapitalCall");

        group.MapPost("/calls/{id:guid}/issue", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new IssueCallCommand(id), ct)))
            .WithName("IssueCapitalCall");

        group.MapPost("/calls/{id:guid}/settle", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SettleCallCommand(id), ct)))
            .WithName("SettleCapitalCall");

        group.MapPost("/calls/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelCallCommand(id), ct)))
            .WithName("CancelCapitalCall");

        // ----- distributions ---------------------------------------------------
        group.MapGet("/distributions", async (string? search, Guid? investmentId, string? status,
                string? type, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                DistributionStatus? distributionStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<DistributionStatus>(status, true, out var parsedStatus))
                    distributionStatus = parsedStatus;

                DistributionType? distributionType = null;
                if (!string.IsNullOrWhiteSpace(type)
                    && Enum.TryParse<DistributionType>(type, true, out var parsedType))
                    distributionType = parsedType;

                return Results.Ok(await sender.Send(new ListDistributionsQuery(
                    search, investmentId, distributionStatus, distributionType,
                    new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListDistributions");

        group.MapGet("/distributions/{id:guid}", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetDistributionQuery(id), ct)))
            .WithName("GetDistribution");

        group.MapPost("/distributions", async (CreateDistributionCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/investment/distributions/{created.Id}", created);
            })
            .WithName("CreateDistribution");

        group.MapPost("/distributions/{id:guid}/approve", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveDistributionCommand(id), ct)))
            .WithName("ApproveDistribution");

        group.MapPost("/distributions/{id:guid}/pay", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new PayDistributionCommand(id), ct)))
            .WithName("PayDistribution");

        group.MapPost("/distributions/{id:guid}/cancel", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelDistributionCommand(id), ct)))
            .WithName("CancelDistribution");

        return app;
    }
}
