using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Messaging.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Messaging.Features.Templates;

public sealed record MessageTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string Channel,
    string? Subject,
    string Body,
    string? Description,
    bool IsActive,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record MessageTemplateOptionDto(
    Guid Id,
    string Code,
    string Name,
    string Channel,
    string? Subject,
    string Body);

internal static class TemplateProjection
{
    public static MessageTemplateDto Detail(MessageTemplate template) =>
        new(
            template.Id,
            template.Code,
            template.Name,
            template.Channel.ToString(),
            template.Subject,
            template.Body,
            template.Description,
            template.IsActive,
            template.CreatedAt,
            template.ModifiedAt);

    public static MessageTemplateOptionDto Option(MessageTemplate template) =>
        new(
            template.Id,
            template.Code,
            template.Name,
            template.Channel.ToString(),
            template.Subject,
            template.Body);
}

internal static class TemplateLoader
{
    public static async Task<MessageTemplate> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<MessageTemplate>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
        ?? throw new NotFoundException("Message template", id);
}

public sealed record ListMessageTemplatesQuery(
    string? Search,
    MessageChannel? Channel,
    bool? Active,
    PageRequest Page) : IQuery<PagedResult<MessageTemplateDto>>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.read";
}

internal sealed class ListMessageTemplatesHandler(IApplicationDbContext db)
    : IQueryHandler<ListMessageTemplatesQuery, PagedResult<MessageTemplateDto>>
{
    public async Task<PagedResult<MessageTemplateDto>> Handle(
        ListMessageTemplatesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<MessageTemplate>().AsNoTracking().AsQueryable();

        if (request.Channel.HasValue) query = query.Where(t => t.Channel == request.Channel.Value);
        if (request.Active.HasValue) query = query.Where(t => t.IsActive == request.Active.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Code.Contains(term)
                || t.Name.Contains(term)
                || (t.Subject != null && t.Subject.Contains(term))
                || (t.Description != null && t.Description.Contains(term))
                || t.Body.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var templates = await query
            .OrderBy(t => t.Code)
            .ThenBy(t => t.Name)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<MessageTemplateDto>(
            templates.Select(TemplateProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record ListMessageTemplateOptionsQuery
    : IQuery<IReadOnlyList<MessageTemplateOptionDto>>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.read";
}

internal sealed class ListMessageTemplateOptionsHandler(IApplicationDbContext db)
    : IQueryHandler<ListMessageTemplateOptionsQuery, IReadOnlyList<MessageTemplateOptionDto>>
{
    public async Task<IReadOnlyList<MessageTemplateOptionDto>> Handle(
        ListMessageTemplateOptionsQuery request,
        CancellationToken cancellationToken)
    {
        var templates = await db.Set<MessageTemplate>().AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        return templates.Select(TemplateProjection.Option).ToArray();
    }
}

public sealed record GetMessageTemplateQuery(Guid Id) : IQuery<MessageTemplateDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.read";
}

internal sealed class GetMessageTemplateHandler(IApplicationDbContext db)
    : IQueryHandler<GetMessageTemplateQuery, MessageTemplateDto>
{
    public async Task<MessageTemplateDto> Handle(
        GetMessageTemplateQuery request,
        CancellationToken cancellationToken)
    {
        var template = await db.Set<MessageTemplate>().AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Message template", request.Id);

        return TemplateProjection.Detail(template);
    }
}

public sealed record CreateMessageTemplateCommand(
    string Code,
    string Name,
    MessageChannel Channel,
    string? Subject,
    string Body,
    string? Description) : ICommand<MessageTemplateDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.create";
}

internal sealed class CreateMessageTemplateValidator : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(MessageTemplate.MaxCodeLength);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(MessageTemplate.MaxNameLength);
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Subject).MaximumLength(MessageTemplate.MaxSubjectLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(MessageTemplate.MaxBodyLength);
        RuleFor(x => x.Description).MaximumLength(MessageTemplate.MaxDescriptionLength);
    }
}

internal sealed class CreateMessageTemplateHandler(IApplicationDbContext db)
    : ICommandHandler<CreateMessageTemplateCommand, MessageTemplateDto>
{
    public async Task<MessageTemplateDto> Handle(
        CreateMessageTemplateCommand request,
        CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (code.Length > MessageTemplate.MaxCodeLength)
            throw new DomainException("messaging.template.code",
                $"The template code must be {MessageTemplate.MaxCodeLength} characters or fewer.");

        var taken = await db.Set<MessageTemplate>().AsNoTracking()
            .AnyAsync(t => t.Code == code, cancellationToken);
        if (taken)
            throw new DomainException("messaging.template.code.duplicate",
                $"A template with the code {code} already exists.");

        var template = MessageTemplate.Create(request.Code, request.Name, request.Channel,
            request.Subject, request.Body, request.Description);
        db.Set<MessageTemplate>().Add(template);
        await db.SaveChangesAsync(cancellationToken);

        return TemplateProjection.Detail(template);
    }
}

public sealed record UpdateMessageTemplateCommand(
    Guid Id,
    string Name,
    MessageChannel Channel,
    string? Subject,
    string Body,
    string? Description) : ICommand<MessageTemplateDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.update";
}

internal sealed class UpdateMessageTemplateValidator : AbstractValidator<UpdateMessageTemplateCommand>
{
    public UpdateMessageTemplateValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(MessageTemplate.MaxNameLength);
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Subject).MaximumLength(MessageTemplate.MaxSubjectLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(MessageTemplate.MaxBodyLength);
        RuleFor(x => x.Description).MaximumLength(MessageTemplate.MaxDescriptionLength);
    }
}

internal sealed class UpdateMessageTemplateHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateMessageTemplateCommand, MessageTemplateDto>
{
    public async Task<MessageTemplateDto> Handle(
        UpdateMessageTemplateCommand request,
        CancellationToken cancellationToken)
    {
        var template = await TemplateLoader.LoadAsync(db, request.Id, cancellationToken);
        template.Update(request.Name, request.Channel, request.Subject, request.Body, request.Description);
        await db.SaveChangesAsync(cancellationToken);

        return TemplateProjection.Detail(template);
    }
}

public sealed record SetMessageTemplateStatusCommand(Guid Id, bool IsActive)
    : ICommand<MessageTemplateDto>, ISecuredRequest
{
    public string? RequiredModule => "messaging";
    public string? RequiredPermission => "messaging.templates.activate";
}

internal sealed class SetMessageTemplateStatusHandler(IApplicationDbContext db)
    : ICommandHandler<SetMessageTemplateStatusCommand, MessageTemplateDto>
{
    public async Task<MessageTemplateDto> Handle(
        SetMessageTemplateStatusCommand request,
        CancellationToken cancellationToken)
    {
        var template = await TemplateLoader.LoadAsync(db, request.Id, cancellationToken);
        template.SetActive(request.IsActive);
        await db.SaveChangesAsync(cancellationToken);

        return TemplateProjection.Detail(template);
    }
}
