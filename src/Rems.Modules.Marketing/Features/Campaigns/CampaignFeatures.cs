using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Marketing.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Marketing.Features.Campaigns;

public sealed record CampaignDto(
    Guid Id,
    string Number,
    string Name,
    string Channel,
    string Objective,
    Guid? AudienceId,
    string? AudienceName,
    string? Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    decimal ActualSpend,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    string? Description,
    string? Notes,
    string Status,
    DateTimeOffset? ScheduledAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record CampaignListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Channel,
    string Objective,
    string Status,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    decimal ActualSpend,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset? CreatedAt);

internal static class CampaignProjection
{
    public static CampaignDto Detail(Campaign campaign, string? audienceName) =>
        new(
            campaign.Id,
            campaign.Number,
            campaign.Name,
            campaign.Channel.ToString(),
            campaign.Objective.ToString(),
            campaign.AudienceId,
            audienceName,
            campaign.Owner,
            campaign.StartDate,
            campaign.EndDate,
            campaign.Budget,
            campaign.ActualSpend,
            campaign.LeadsGenerated,
            campaign.Conversions,
            campaign.AttributedRevenue,
            campaign.Description,
            campaign.Notes,
            campaign.Status.ToString(),
            campaign.ScheduledAt,
            campaign.StartedAt,
            campaign.CompletedAt,
            campaign.CancelledAt,
            campaign.CancelReason,
            campaign.CreatedAt,
            campaign.ModifiedAt);

    public static CampaignListItemDto ListItem(Campaign campaign) =>
        new(
            campaign.Id,
            campaign.Number,
            campaign.Name,
            campaign.Channel.ToString(),
            campaign.Objective.ToString(),
            campaign.Status.ToString(),
            campaign.StartDate,
            campaign.EndDate,
            campaign.Budget,
            campaign.ActualSpend,
            campaign.LeadsGenerated,
            campaign.Conversions,
            campaign.AttributedRevenue,
            campaign.ModifiedAt,
            campaign.CreatedAt);
}

internal static class CampaignLoader
{
    public static async Task<Campaign> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Campaign>()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Campaign", id);

    public static async Task<CampaignDto> DetailAsync(
        IApplicationDbContext db,
        Campaign campaign,
        CancellationToken cancellationToken)
    {
        string? audienceName = null;
        if (campaign.AudienceId is not null)
        {
            audienceName = await db.Set<MarketingAudience>().AsNoTracking()
                .Where(a => a.Id == campaign.AudienceId.Value)
                .Select(a => a.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return CampaignProjection.Detail(campaign, audienceName);
    }
}

internal static class CampaignNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"CMP-{clock.Today.Year:0000}-";
        var last = await db.Set<Campaign>()
            .IgnoreQueryFilters()
            .Where(c => c.Number.StartsWith(prefix))
            .OrderByDescending(c => c.Number)
            .Select(c => c.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

internal static class CampaignAudienceResolver
{
    public static async Task<Guid?> ResolveAsync(
        IApplicationDbContext db,
        Guid? audienceId,
        CancellationToken cancellationToken)
    {
        if (audienceId is null || audienceId == Guid.Empty) return null;

        var audience = await db.Set<MarketingAudience>().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == audienceId.Value, cancellationToken)
            ?? throw new NotFoundException("Marketing audience", audienceId.Value);

        if (!audience.IsActive)
            throw new DomainException("marketing.audience.inactive",
                "Inactive audiences cannot be used for campaigns.");

        return audience.Id;
    }
}

public sealed record ListCampaignsQuery(
    string? Search,
    CampaignChannel? Channel,
    CampaignStatus? Status,
    PageRequest Page) : IQuery<PagedResult<CampaignListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.read";
}

internal sealed class ListCampaignsHandler(IApplicationDbContext db)
    : IQueryHandler<ListCampaignsQuery, PagedResult<CampaignListItemDto>>
{
    public async Task<PagedResult<CampaignListItemDto>> Handle(
        ListCampaignsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Campaign>().AsNoTracking().AsQueryable();

        if (request.Channel.HasValue) query = query.Where(c => c.Channel == request.Channel.Value);
        if (request.Status.HasValue) query = query.Where(c => c.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(term)
                || c.Name.Contains(term)
                || (c.Owner != null && c.Owner.Contains(term))
                || (c.Description != null && c.Description.Contains(term))
                || (c.Notes != null && c.Notes.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var campaigns = await query
            .OrderByDescending(c => c.ModifiedAt ?? c.CreatedAt)
            .ThenByDescending(c => c.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CampaignListItemDto>(
            campaigns.Select(CampaignProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetCampaignQuery(Guid Id) : IQuery<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.read";
}

internal sealed class GetCampaignHandler(IApplicationDbContext db)
    : IQueryHandler<GetCampaignQuery, CampaignDto>
{
    public async Task<CampaignDto> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        var campaign = await db.Set<Campaign>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Campaign", request.Id);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record CreateCampaignCommand(
    string Name,
    CampaignChannel Channel,
    CampaignObjective Objective,
    Guid? AudienceId,
    string? Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    string? Description,
    string? Notes) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.create";
}

internal sealed class CreateCampaignValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Campaign.MaxNameLength);
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Objective).IsInEnum();
        RuleFor(x => x.Owner).MaximumLength(Campaign.MaxOwnerLength);
        RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
        RuleFor(x => x.EndDate).NotEqual(default(DateOnly))
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("The end date cannot be before the start date.");
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).MaximumLength(Campaign.MaxDescriptionLength);
        RuleFor(x => x.Notes).MaximumLength(Campaign.MaxNotesLength);
    }
}

internal sealed class CreateCampaignHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        CreateCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var audienceId = await CampaignAudienceResolver.ResolveAsync(db, request.AudienceId, cancellationToken);
        var number = await CampaignNumbers.NextAsync(db, clock, cancellationToken);
        var campaign = Campaign.Create(number, request.Name, request.Channel, request.Objective,
            audienceId, request.Owner, request.StartDate, request.EndDate, request.Budget,
            request.Description, request.Notes);

        db.Set<Campaign>().Add(campaign);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record UpdateCampaignCommand(
    Guid Id,
    string Name,
    CampaignChannel Channel,
    CampaignObjective Objective,
    Guid? AudienceId,
    string? Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal Budget,
    string? Description,
    string? Notes) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.update";
}

internal sealed class UpdateCampaignValidator : AbstractValidator<UpdateCampaignCommand>
{
    public UpdateCampaignValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Campaign.MaxNameLength);
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Objective).IsInEnum();
        RuleFor(x => x.Owner).MaximumLength(Campaign.MaxOwnerLength);
        RuleFor(x => x.StartDate).NotEqual(default(DateOnly));
        RuleFor(x => x.EndDate).NotEqual(default(DateOnly))
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("The end date cannot be before the start date.");
        RuleFor(x => x.Budget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Description).MaximumLength(Campaign.MaxDescriptionLength);
        RuleFor(x => x.Notes).MaximumLength(Campaign.MaxNotesLength);
    }
}

internal sealed class UpdateCampaignHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        UpdateCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        var audienceId = await CampaignAudienceResolver.ResolveAsync(db, request.AudienceId, cancellationToken);
        campaign.Update(request.Name, request.Channel, request.Objective, audienceId, request.Owner,
            request.StartDate, request.EndDate, request.Budget, request.Description, request.Notes);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record ScheduleCampaignCommand(Guid Id) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.schedule";
}

internal sealed class ScheduleCampaignHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ScheduleCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        ScheduleCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        campaign.Schedule(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record StartCampaignCommand(Guid Id) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.start";
}

internal sealed class StartCampaignHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<StartCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        StartCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        campaign.Start(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record CompleteCampaignCommand(Guid Id) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.complete";
}

internal sealed class CompleteCampaignHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CompleteCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        CompleteCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        campaign.Complete(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record CancelCampaignCommand(Guid Id, string? Reason)
    : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.cancel";
}

internal sealed class CancelCampaignValidator : AbstractValidator<CancelCampaignCommand>
{
    public CancelCampaignValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(Campaign.MaxCancelReasonLength)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}

internal sealed class CancelCampaignHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CancelCampaignCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        CancelCampaignCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        campaign.Cancel(clock.UtcNow, request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}

public sealed record RecordCampaignResultsCommand(
    Guid Id,
    int LeadsGenerated,
    int Conversions,
    decimal AttributedRevenue,
    decimal ActualSpend) : ICommand<CampaignDto>, ISecuredRequest
{
    public string? RequiredModule => "marketing";
    public string? RequiredPermission => "marketing.campaigns.results";
}

internal sealed class RecordCampaignResultsValidator : AbstractValidator<RecordCampaignResultsCommand>
{
    public RecordCampaignResultsValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.LeadsGenerated).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Conversions).GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(x => x.LeadsGenerated)
            .WithMessage("Conversions cannot exceed the leads generated.");
        RuleFor(x => x.AttributedRevenue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ActualSpend).GreaterThanOrEqualTo(0);
    }
}

internal sealed class RecordCampaignResultsHandler(IApplicationDbContext db)
    : ICommandHandler<RecordCampaignResultsCommand, CampaignDto>
{
    public async Task<CampaignDto> Handle(
        RecordCampaignResultsCommand request,
        CancellationToken cancellationToken)
    {
        var campaign = await CampaignLoader.LoadAsync(db, request.Id, cancellationToken);
        campaign.RecordResults(request.LeadsGenerated, request.Conversions,
            request.AttributedRevenue, request.ActualSpend);
        await db.SaveChangesAsync(cancellationToken);

        return await CampaignLoader.DetailAsync(db, campaign, cancellationToken);
    }
}
