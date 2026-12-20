using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.HelpDesk.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.HelpDesk.Features.Knowledge;

public sealed record KnowledgeArticleDto(
    Guid Id,
    string Number,
    string Title,
    string Category,
    string? Summary,
    string Content,
    string? Tags,
    string? Author,
    string Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record KnowledgeArticleListItemDto(
    Guid Id,
    string Number,
    string Title,
    string Category,
    string? Summary,
    string? Tags,
    string? Author,
    string Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? ModifiedAt,
    DateTimeOffset? CreatedAt);

internal static class KnowledgeProjection
{
    public static KnowledgeArticleDto Detail(KnowledgeArticle article) =>
        new(
            article.Id,
            article.Number,
            article.Title,
            article.Category,
            article.Summary,
            article.Content,
            article.Tags,
            article.Author,
            article.Status.ToString(),
            article.PublishedAt,
            article.ArchivedAt,
            article.CreatedAt,
            article.ModifiedAt);

    public static KnowledgeArticleListItemDto ListItem(KnowledgeArticle article) =>
        new(
            article.Id,
            article.Number,
            article.Title,
            article.Category,
            article.Summary,
            article.Tags,
            article.Author,
            article.Status.ToString(),
            article.PublishedAt,
            article.ArchivedAt,
            article.ModifiedAt,
            article.CreatedAt);
}

internal static class KnowledgeLoader
{
    public static async Task<KnowledgeArticle> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<KnowledgeArticle>()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Knowledge article", id);

    public static async Task<KnowledgeArticleDto> DetailAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken)
    {
        var article = await db.Set<KnowledgeArticle>().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException("Knowledge article", id);
        return KnowledgeProjection.Detail(article);
    }
}

internal static class KnowledgeNumbers
{
    public static async Task<string> NextAsync(
        IApplicationDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var prefix = $"KB-{clock.Today.Year:0000}-";
        var last = await db.Set<KnowledgeArticle>()
            .IgnoreQueryFilters()
            .Where(a => a.Number.StartsWith(prefix))
            .OrderByDescending(a => a.Number)
            .Select(a => a.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is { Length: > 0 } && int.TryParse(last[prefix.Length..], out var parsed)) next = parsed + 1;
        return $"{prefix}{next:0000}";
    }
}

public sealed record ListKnowledgeArticlesQuery(
    string? Search,
    ArticleStatus? Status,
    PageRequest Page) : IQuery<PagedResult<KnowledgeArticleListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.read";
}

internal sealed class ListKnowledgeArticlesHandler(IApplicationDbContext db)
    : IQueryHandler<ListKnowledgeArticlesQuery, PagedResult<KnowledgeArticleListItemDto>>
{
    public async Task<PagedResult<KnowledgeArticleListItemDto>> Handle(
        ListKnowledgeArticlesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<KnowledgeArticle>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue) query = query.Where(a => a.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => a.Number.Contains(term)
                || a.Title.Contains(term)
                || a.Category.Contains(term)
                || a.Content.Contains(term)
                || (a.Summary != null && a.Summary.Contains(term))
                || (a.Tags != null && a.Tags.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var articles = await query
            .OrderByDescending(a => a.ModifiedAt ?? a.CreatedAt)
            .ThenByDescending(a => a.Number)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<KnowledgeArticleListItemDto>(
            articles.Select(KnowledgeProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetKnowledgeArticleQuery(Guid Id)
    : IQuery<KnowledgeArticleDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.read";
}

internal sealed class GetKnowledgeArticleHandler(IApplicationDbContext db)
    : IQueryHandler<GetKnowledgeArticleQuery, KnowledgeArticleDto>
{
    public async Task<KnowledgeArticleDto> Handle(
        GetKnowledgeArticleQuery request,
        CancellationToken cancellationToken) =>
        await KnowledgeLoader.DetailAsync(db, request.Id, cancellationToken);
}

public sealed record CreateKnowledgeArticleCommand(
    string Title,
    string? Category,
    string? Summary,
    string Content,
    string? Tags,
    string? Author) : ICommand<KnowledgeArticleDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.create";
}

internal sealed class CreateKnowledgeArticleValidator : AbstractValidator<CreateKnowledgeArticleCommand>
{
    public CreateKnowledgeArticleValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(KnowledgeArticle.MaxTitleLength);
        RuleFor(x => x.Category).MaximumLength(KnowledgeArticle.MaxCategoryLength);
        RuleFor(x => x.Summary).MaximumLength(KnowledgeArticle.MaxSummaryLength);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(KnowledgeArticle.MaxContentLength);
        RuleFor(x => x.Tags).MaximumLength(KnowledgeArticle.MaxTagsLength);
        RuleFor(x => x.Author).MaximumLength(KnowledgeArticle.MaxAuthorLength);
    }
}

internal sealed class CreateKnowledgeArticleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<KnowledgeArticleDto> Handle(
        CreateKnowledgeArticleCommand request,
        CancellationToken cancellationToken)
    {
        var number = await KnowledgeNumbers.NextAsync(db, clock, cancellationToken);
        var article = KnowledgeArticle.Create(number, request.Title, request.Category,
            request.Summary, request.Content, request.Tags, request.Author);
        db.Set<KnowledgeArticle>().Add(article);
        await db.SaveChangesAsync(cancellationToken);

        return KnowledgeProjection.Detail(article);
    }
}

public sealed record UpdateKnowledgeArticleCommand(
    Guid Id,
    string Title,
    string? Category,
    string? Summary,
    string Content,
    string? Tags,
    string? Author) : ICommand<KnowledgeArticleDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.update";
}

internal sealed class UpdateKnowledgeArticleValidator : AbstractValidator<UpdateKnowledgeArticleCommand>
{
    public UpdateKnowledgeArticleValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(KnowledgeArticle.MaxTitleLength);
        RuleFor(x => x.Category).MaximumLength(KnowledgeArticle.MaxCategoryLength);
        RuleFor(x => x.Summary).MaximumLength(KnowledgeArticle.MaxSummaryLength);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(KnowledgeArticle.MaxContentLength);
        RuleFor(x => x.Tags).MaximumLength(KnowledgeArticle.MaxTagsLength);
        RuleFor(x => x.Author).MaximumLength(KnowledgeArticle.MaxAuthorLength);
    }
}

internal sealed class UpdateKnowledgeArticleHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<KnowledgeArticleDto> Handle(
        UpdateKnowledgeArticleCommand request,
        CancellationToken cancellationToken)
    {
        var article = await KnowledgeLoader.LoadAsync(db, request.Id, cancellationToken);
        article.Update(request.Title, request.Category, request.Summary,
            request.Content, request.Tags, request.Author);
        await db.SaveChangesAsync(cancellationToken);

        return KnowledgeProjection.Detail(article);
    }
}

public sealed record PublishKnowledgeArticleCommand(Guid Id)
    : ICommand<KnowledgeArticleDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.publish";
}

internal sealed class PublishKnowledgeArticleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<PublishKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<KnowledgeArticleDto> Handle(
        PublishKnowledgeArticleCommand request,
        CancellationToken cancellationToken)
    {
        var article = await KnowledgeLoader.LoadAsync(db, request.Id, cancellationToken);
        article.Publish(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return KnowledgeProjection.Detail(article);
    }
}

public sealed record ArchiveKnowledgeArticleCommand(Guid Id)
    : ICommand<KnowledgeArticleDto>, ISecuredRequest
{
    public string? RequiredModule => "helpdesk";
    public string? RequiredPermission => "helpdesk.knowledge.archive";
}

internal sealed class ArchiveKnowledgeArticleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<KnowledgeArticleDto> Handle(
        ArchiveKnowledgeArticleCommand request,
        CancellationToken cancellationToken)
    {
        var article = await KnowledgeLoader.LoadAsync(db, request.Id, cancellationToken);
        article.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return KnowledgeProjection.Detail(article);
    }
}
