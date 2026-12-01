using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Sales.Domain;
using Rems.Modules.Sales.Features.Shared;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Sales.Features.Quotes;

public sealed record QuoteLineDto(
    Guid Id,
    string Description,
    string ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal LineTotal,
    int SortOrder);

public sealed record QuoteListItemDto(
    Guid Id,
    string Number,
    Guid? CustomerId,
    string CustomerName,
    Guid? LeadId,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    DateOnly Date,
    DateOnly ValidUntil,
    string Currency,
    decimal Total,
    string Status,
    string? SalesRep,
    DateTimeOffset CreatedAt);

public sealed record QuoteDto(
    Guid Id,
    string Number,
    Guid? CustomerId,
    string CustomerName,
    Guid? LeadId,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    DateOnly Date,
    DateOnly ValidUntil,
    string Currency,
    decimal SubTotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal Total,
    string Status,
    Guid? SalesRepId,
    string? SalesRep,
    string? Terms,
    string? Notes,
    DateTimeOffset? SentAt,
    DateTimeOffset? AcceptedAt,
    string? RejectionReason,
    IReadOnlyList<QuoteLineDto> Lines,
    DateTimeOffset CreatedAt);

public sealed record QuoteConversionDto(Guid QuoteId, Guid ContractId, string ContractNumber);

public sealed record QuoteLineInput(
    string Description,
    QuoteLineType ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal TaxAmount);

internal static class QuoteMappings
{
    public static QuoteLineDto ToDto(QuoteLine line) => new(
        line.Id,
        line.Description,
        line.ItemType.ToString(),
        line.ReferenceId,
        line.Quantity,
        line.UnitPrice,
        line.DiscountPercent,
        line.DiscountAmount,
        line.TaxAmount,
        line.LineTotal,
        line.SortOrder);

    public static QuoteListItemDto ToListItem(Quote quote, SalesLookup lookup) => new(
        quote.Id,
        quote.Number,
        quote.CustomerId,
        lookup.CustomerName(quote.CustomerId),
        quote.LeadId,
        quote.DevelopmentId,
        lookup.DevelopmentName(quote.DevelopmentId),
        quote.PlotId,
        lookup.PlotNumber(quote.PlotId),
        quote.Date,
        quote.ValidUntil,
        quote.Currency,
        quote.Total,
        quote.Status.ToString(),
        lookup.UserName(quote.SalesRepId),
        quote.CreatedAt);

    public static QuoteDto ToDto(Quote quote, SalesLookup lookup) => new(
        quote.Id,
        quote.Number,
        quote.CustomerId,
        lookup.CustomerName(quote.CustomerId),
        quote.LeadId,
        quote.DevelopmentId,
        lookup.DevelopmentName(quote.DevelopmentId),
        quote.PlotId,
        lookup.PlotNumber(quote.PlotId),
        quote.Date,
        quote.ValidUntil,
        quote.Currency,
        quote.SubTotal,
        quote.DiscountTotal,
        quote.TaxTotal,
        quote.Total,
        quote.Status.ToString(),
        quote.SalesRepId,
        lookup.UserName(quote.SalesRepId),
        quote.Terms,
        quote.Notes,
        quote.SentAt,
        quote.AcceptedAt,
        quote.RejectionReason,
        quote.Lines.OrderBy(l => l.SortOrder).Select(ToDto).ToArray(),
        quote.CreatedAt);
}

public sealed record CreateQuoteCommand(
    Guid? CustomerId,
    Guid? LeadId,
    Guid DevelopmentId,
    Guid? PlotId,
    string Currency,
    int ValidDays,
    Guid? SalesRepId,
    string? Terms,
    string? Notes,
    IReadOnlyList<QuoteLineInput> Lines) : ICommand<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.create";
}

internal sealed class CreateQuoteValidator : AbstractValidator<CreateQuoteCommand>
{
    public CreateQuoteValidator()
    {
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ValidDays).InclusiveBetween(1, 120);
        RuleFor(x => x.Terms).MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class CreateQuoteHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock,
    ICurrentUser currentUser) : ICommandHandler<CreateQuoteCommand, QuoteDto>
{
    public async Task<QuoteDto> Handle(CreateQuoteCommand request, CancellationToken cancellationToken)
    {
        if (request.CustomerId is null && request.LeadId is null)
            throw new DomainException("quote.party.required", "A quote needs a customer or a lead.");

        var lookup = await directory.ResolveAsync(
            request.CustomerId is { } customerId ? [customerId] : [],
            [request.DevelopmentId],
            request.PlotId is { } plotId ? [plotId] : [],
            [],
            cancellationToken);

        if (request.CustomerId is not null && lookup.Customer(request.CustomerId) is null)
            throw new NotFoundException("Customer", request.CustomerId);
        if (lookup.Development(request.DevelopmentId) is null)
            throw new NotFoundException("Development", request.DevelopmentId);

        var plot = lookup.Plot(request.PlotId);
        if (request.PlotId is not null && plot is null)
            throw new NotFoundException("Plot", request.PlotId);
        if (plot is not null && plot.DevelopmentId != request.DevelopmentId)
            throw new ConflictException("The selected plot belongs to a different development.");

        var now = clock.UtcNow;
        var number = await SalesNumbers.NextQuoteAsync(db, DateOnly.FromDateTime(now.UtcDateTime), cancellationToken);
        var quote = Quote.Create(
            number,
            request.CustomerId,
            request.LeadId,
            request.DevelopmentId,
            request.PlotId,
            request.Currency,
            request.ValidDays,
            request.SalesRepId ?? currentUser.UserId,
            request.Terms,
            request.Notes,
            now);

        var lines = BuildLines(request.Lines);
        if (lines.Count == 0 && plot is not null)
        {
            lines.Add(QuoteLine.Create(
                $"Plot {plot.PlotNumber} — {plot.DevelopmentName}",
                QuoteLineType.Plot,
                plot.Id,
                1,
                plot.Price,
                0,
                0));
        }

        if (lines.Count == 0)
            throw new DomainException("quote.empty", "Add at least one line to the quote.");

        quote.ReplaceLines(lines);
        db.Set<Quote>().Add(quote);
        await db.SaveChangesAsync(cancellationToken);

        var resolved = await directory.ResolveAsync(
            quote.CustomerId is { } id ? [id] : [],
            [quote.DevelopmentId],
            quote.PlotId is { } plotKey ? [plotKey] : [],
            quote.SalesRepId is { } rep ? [rep] : [],
            cancellationToken);

        return QuoteMappings.ToDto(quote, resolved);
    }

    internal static List<QuoteLine> BuildLines(IEnumerable<QuoteLineInput> lines) =>
        lines.Select(line => QuoteLine.Create(
                line.Description,
                line.ItemType,
                line.ReferenceId,
                line.Quantity,
                line.UnitPrice,
                line.DiscountPercent,
                line.TaxAmount))
            .ToList();
}

public sealed record UpdateQuoteCommand(
    Guid Id,
    Guid? CustomerId,
    Guid? LeadId,
    Guid DevelopmentId,
    Guid? PlotId,
    string Currency,
    int ValidDays,
    Guid? SalesRepId,
    string? Terms,
    string? Notes,
    IReadOnlyList<QuoteLineInput> Lines) : ICommand<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.update";
}

internal sealed class UpdateQuoteValidator : AbstractValidator<UpdateQuoteCommand>
{
    public UpdateQuoteValidator()
    {
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.ValidDays).InclusiveBetween(1, 120);
        RuleFor(x => x.Terms).MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Description).NotEmpty().MaximumLength(300);
            line.RuleFor(x => x.Quantity).GreaterThan(0);
            line.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100);
            line.RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
        });
    }
}

internal sealed class UpdateQuoteHandler(
    IApplicationDbContext db,
    SalesDirectory directory) : ICommandHandler<UpdateQuoteCommand, QuoteDto>
{
    public async Task<QuoteDto> Handle(UpdateQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await db.Set<Quote>()
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Quote", request.Id);

        if (quote.Status != QuoteStatus.Draft)
            throw new ConflictException("Only a draft quote can be edited.");

        if (request.CustomerId is null && request.LeadId is null)
            throw new DomainException("quote.party.required", "A quote needs a customer or a lead.");

        var lookup = await directory.ResolveAsync(
            request.CustomerId is { } customerId ? [customerId] : [],
            [request.DevelopmentId],
            request.PlotId is { } plotId ? [plotId] : [],
            [],
            cancellationToken);

        if (request.CustomerId is not null && lookup.Customer(request.CustomerId) is null)
            throw new NotFoundException("Customer", request.CustomerId);
        if (lookup.Development(request.DevelopmentId) is null)
            throw new NotFoundException("Development", request.DevelopmentId);

        var plot = lookup.Plot(request.PlotId);
        if (request.PlotId is not null && plot is null)
            throw new NotFoundException("Plot", request.PlotId);
        if (plot is not null && plot.DevelopmentId != request.DevelopmentId)
            throw new ConflictException("The selected plot belongs to a different development.");

        quote.CustomerId = request.CustomerId;
        quote.LeadId = request.LeadId;
        quote.DevelopmentId = request.DevelopmentId;
        quote.PlotId = request.PlotId;
        quote.Currency = Quote.NormaliseCurrency(request.Currency);
        quote.ValidUntil = quote.Date.AddDays(request.ValidDays);
        quote.SalesRepId = request.SalesRepId;
        quote.Terms = Quote.Clean(request.Terms);
        quote.Notes = Quote.Clean(request.Notes);

        var lines = CreateQuoteHandler.BuildLines(request.Lines);
        if (lines.Count == 0 && plot is not null)
        {
            lines.Add(QuoteLine.Create(
                $"Plot {plot.PlotNumber} — {plot.DevelopmentName}",
                QuoteLineType.Plot,
                plot.Id,
                1,
                plot.Price,
                0,
                0));
        }

        quote.ReplaceLines(lines);
        await db.SaveChangesAsync(cancellationToken);

        var resolved = await directory.ResolveAsync(
            quote.CustomerId is { } id ? [id] : [],
            [quote.DevelopmentId],
            quote.PlotId is { } plotKey ? [plotKey] : [],
            quote.SalesRepId is { } rep ? [rep] : [],
            cancellationToken);

        return QuoteMappings.ToDto(quote, resolved);
    }
}

public sealed record ListQuotesQuery(
    QuoteStatus? Status,
    string? Search,
    PageRequest Page) : IQuery<PagedResult<QuoteListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.read";
}

internal sealed class ListQuotesHandler(IApplicationDbContext db, SalesDirectory directory)
    : IQueryHandler<ListQuotesQuery, PagedResult<QuoteListItemDto>>
{
    public async Task<PagedResult<QuoteListItemDto>> Handle(ListQuotesQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Quote>().AsNoTracking();

        if (request.Status.HasValue) query = query.Where(q => q.Status == request.Status.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(q => q.Number.Contains(term) || (q.Notes != null && q.Notes.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var quotes = await query
            .OrderByDescending(q => q.Date)
            .ThenByDescending(q => q.CreatedAt)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var lookup = await directory.ResolveAsync(
            quotes.Where(q => q.CustomerId.HasValue).Select(q => q.CustomerId!.Value),
            quotes.Select(q => q.DevelopmentId),
            quotes.Where(q => q.PlotId.HasValue).Select(q => q.PlotId!.Value),
            quotes.Where(q => q.SalesRepId.HasValue).Select(q => q.SalesRepId!.Value),
            cancellationToken);

        var items = quotes.Select(q => QuoteMappings.ToListItem(q, lookup)).ToArray();
        return new PagedResult<QuoteListItemDto>(items, page.SafePage, page.SafePageSize, total);
    }
}

public sealed record GetQuoteQuery(Guid Id) : IQuery<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.read";
}

internal sealed class GetQuoteHandler(IApplicationDbContext db, SalesDirectory directory)
    : IQueryHandler<GetQuoteQuery, QuoteDto>
{
    public async Task<QuoteDto> Handle(GetQuoteQuery request, CancellationToken cancellationToken)
    {
        var quote = await db.Set<Quote>().AsNoTracking()
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Quote", request.Id);

        var lookup = await directory.ResolveAsync(
            quote.CustomerId is { } id ? [id] : [],
            [quote.DevelopmentId],
            quote.PlotId is { } plot ? [plot] : [],
            quote.SalesRepId is { } rep ? [rep] : [],
            cancellationToken);

        return QuoteMappings.ToDto(quote, lookup);
    }
}

public sealed record SendQuoteCommand(Guid Id) : ICommand<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.send";
}

internal sealed class SendQuoteHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<SendQuoteCommand, QuoteDto>
{
    public async Task<QuoteDto> Handle(SendQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await LoadAsync(db, request.Id, cancellationToken);
        quote.Send(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await LoadDtoAsync(quote, directory, cancellationToken);
    }

    internal static async Task<Quote> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken) =>
        await db.Set<Quote>().Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == id, cancellationToken)
        ?? throw new NotFoundException("Quote", id);

    internal static async Task<QuoteDto> LoadDtoAsync(Quote quote, SalesDirectory directory, CancellationToken cancellationToken)
    {
        var lookup = await directory.ResolveAsync(
            quote.CustomerId is { } id ? [id] : [],
            [quote.DevelopmentId],
            quote.PlotId is { } plot ? [plot] : [],
            quote.SalesRepId is { } rep ? [rep] : [],
            cancellationToken);
        return QuoteMappings.ToDto(quote, lookup);
    }
}

public sealed record AcceptQuoteCommand(Guid Id) : ICommand<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.accept";
}

internal sealed class AcceptQuoteHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<AcceptQuoteCommand, QuoteDto>
{
    public async Task<QuoteDto> Handle(AcceptQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await SendQuoteHandler.LoadAsync(db, request.Id, cancellationToken);
        quote.Accept(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await SendQuoteHandler.LoadDtoAsync(quote, directory, cancellationToken);
    }
}

public sealed record RejectQuoteCommand(Guid Id, string Reason) : ICommand<QuoteDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.reject";
}

internal sealed class RejectQuoteHandler(
    IApplicationDbContext db,
    SalesDirectory directory,
    IClock clock) : ICommandHandler<RejectQuoteCommand, QuoteDto>
{
    public async Task<QuoteDto> Handle(RejectQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await SendQuoteHandler.LoadAsync(db, request.Id, cancellationToken);
        quote.Reject(request.Reason, clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return await SendQuoteHandler.LoadDtoAsync(quote, directory, cancellationToken);
    }
}

public sealed record ConvertQuoteCommand(Guid Id, decimal? DepositAmount, ContractType Type)
    : ICommand<QuoteConversionDto>, ISecuredRequest
{
    public string? RequiredModule => "sales";
    public string? RequiredPermission => "sales.quotes.convert";
}

internal sealed class ConvertQuoteHandler(
    IApplicationDbContext db,
    IClock clock) : ICommandHandler<ConvertQuoteCommand, QuoteConversionDto>
{
    public async Task<QuoteConversionDto> Handle(ConvertQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await SendQuoteHandler.LoadAsync(db, request.Id, cancellationToken);

        if (quote.CustomerId is null)
            throw new ConflictException("Convert the linked lead to a customer before creating a contract.");
        if (quote.Status != QuoteStatus.Accepted)
            throw new ConflictException("Only an accepted quote can be converted.");

        var now = clock.UtcNow;
        var number = await SalesNumbers.NextContractAsync(db, DateOnly.FromDateTime(now.UtcDateTime), cancellationToken);
        var deposit = request.DepositAmount ?? decimal.Round(quote.Total * 0.2m, 2, MidpointRounding.AwayFromZero);
        if (deposit < 0 || deposit > quote.Total)
            throw new DomainException("contract.deposit.invalid", "The deposit must be between zero and the quote total.");

        var contract = Contract.Create(
            number,
            quote.CustomerId.Value,
            quote.DevelopmentId,
            quote.PlotId,
            quote.Id,
            null,
            request.Type,
            quote.Currency,
            quote.Total,
            quote.DiscountTotal,
            quote.TaxTotal,
            deposit,
            quote.SalesRepId,
            quote.Terms,
            null,
            now);

        contract.ReplaceLines(quote.Lines.OrderBy(l => l.SortOrder).Select(l => ContractLine.Create(
            l.Description,
            l.ItemType,
            l.ReferenceId,
            l.Quantity,
            l.UnitPrice,
            l.DiscountAmount,
            l.TaxAmount)));

        quote.Convert();
        db.Set<Contract>().Add(contract);
        await db.SaveChangesAsync(cancellationToken);

        return new QuoteConversionDto(quote.Id, contract.Id, contract.Number);
    }
}
