using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Accounting.Domain;
using Rems.Modules.Accounting.Features.Accounts;
using Rems.Modules.Accounting.Features.Invoices;
using Rems.Modules.Accounting.Features.Journals;
using Rems.Modules.Accounting.Features.Lookups;
using Rems.Modules.Accounting.Features.Reports;
using Rems.Modules.Accounting.Features.Shared;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Accounting;

public static class AccountingModule
{
    public const string Name = "accounting";

    public static IServiceCollection AddAccountingModule(this IServiceCollection services)
    {
        services.AddScoped<AccountingDirectory>();
        return services;
    }

    public static IEndpointRouteBuilder MapAccountingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/accounting").WithTags("Accounting");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetAccountingDashboardQuery(), ct)))
            .WithName("GetAccountingDashboard");

        // ----- chart of accounts ----------------------------------------------
        group.MapGet("/accounts", async (string? search, string? type, bool? includeInactive,
                ISender sender, CancellationToken ct) =>
            {
                AccountType? accountType = null;
                if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<AccountType>(type, true, out var parsed))
                    accountType = parsed;

                return Results.Ok(await sender.Send(
                    new ListAccountsQuery(search, accountType, includeInactive ?? false), ct));
            })
            .WithName("ListAccounts");

        group.MapGet("/accounts/options", async (bool? postableOnly,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new AccountOptionsQuery(postableOnly ?? true), ct)))
            .WithName("ListAccountOptions");

        group.MapPost("/accounts", async (CreateAccountCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/accounting/accounts/{created.Id}", created);
            })
            .WithName("CreateAccount");

        group.MapPut("/accounts/{id:guid}", async (Guid id, UpdateAccountCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateAccount");

        group.MapGet("/reports/trial-balance", async (DateOnly? from, DateOnly? to,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetTrialBalanceQuery(from, to), ct)))
            .WithName("GetTrialBalance");

        // ----- journals --------------------------------------------------------
        group.MapGet("/journals", async (string? status, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                JournalStatus? journalStatus = null;
                if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<JournalStatus>(status, true, out var parsed))
                    journalStatus = parsed;

                return Results.Ok(await sender.Send(
                    new ListJournalsQuery(journalStatus, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListJournals");

        group.MapGet("/journals/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetJournalQuery(id), ct)))
            .WithName("GetJournal");

        group.MapPost("/journals", async (CreateJournalCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/accounting/journals/{created.Id}", created);
            })
            .WithName("CreateJournal");

        group.MapPost("/journals/{id:guid}/post", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new PostJournalCommand(id), ct)))
            .WithName("PostJournal");

        group.MapDelete("/journals/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteJournalCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteJournal");

        // ----- sales invoices --------------------------------------------------
        group.MapGet("/invoices", async (string? status, string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListInvoicesQuery(status, search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListInvoices");

        group.MapGet("/invoices/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetInvoiceQuery(id), ct)))
            .WithName("GetInvoice");

        group.MapPost("/invoices", async (CreateInvoiceCommand command, ISender sender, CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/accounting/invoices/{created.Id}", created);
            })
            .WithName("CreateInvoice");

        group.MapPost("/invoices/{id:guid}/issue", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new IssueInvoiceCommand(id), ct)))
            .WithName("IssueInvoice");

        group.MapPost("/invoices/{id:guid}/void", async (Guid id, ReasonBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new VoidInvoiceCommand(id, body.Reason), ct)))
            .WithName("VoidInvoice");

        group.MapPost("/invoices/{id:guid}/receipts", async (Guid id, ReceiptBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RecordReceiptCommand(
                    id, body.Date, body.Amount, body.Method, body.Reference, body.Notes), ct)))
            .WithName("RecordInvoiceReceipt");

        group.MapGet("/receipts", async (string? search, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ListReceiptsQuery(search, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListReceipts");

        // ----- lookups ---------------------------------------------------------
        group.MapGet("/lookups/customers", async (string? search, int? limit,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SearchAccountingCustomersQuery(search, limit ?? 25), ct)))
            .WithName("SearchAccountingCustomers");

        return app;
    }

    public sealed record ReasonBody(string Reason);

    public sealed record ReceiptBody(
        DateOnly Date,
        decimal Amount,
        PaymentMethod Method,
        string? Reference,
        string? Notes);
}
