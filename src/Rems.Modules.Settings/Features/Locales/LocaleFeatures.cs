using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Settings.Features.Locales;

public sealed record LocaleSettingDto(
    Guid Id,
    string Code,
    string Name,
    string NativeName,
    string DateFormat,
    string CurrencyCode,
    string TimeZone,
    string DecimalSeparator,
    string ThousandSeparator,
    string Direction,
    bool IsDefault,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

internal static class LocaleProjection
{
    public static LocaleSettingDto Detail(LocaleSetting locale) =>
        new(
            locale.Id,
            locale.Code,
            locale.Name,
            locale.NativeName,
            locale.DateFormat,
            locale.CurrencyCode,
            locale.TimeZone,
            locale.DecimalSeparator,
            locale.ThousandSeparator,
            locale.Direction.ToString(),
            locale.IsDefault,
            locale.Status.ToString(),
            locale.ArchivedAt,
            locale.CreatedAt,
            locale.ModifiedAt);
}

public sealed record ListLocalesQuery(
    string? Search,
    TextDirection? Direction,
    SettingStatus? Status,
    PageRequest Page) : IQuery<PagedResult<LocaleSettingDto>>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.read";
}

internal sealed class ListLocalesHandler(IApplicationDbContext db)
    : IQueryHandler<ListLocalesQuery, PagedResult<LocaleSettingDto>>
{
    public async Task<PagedResult<LocaleSettingDto>> Handle(
        ListLocalesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<LocaleSetting>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(l => l.Status == request.Status.Value);
        if (request.Direction.HasValue)
            query = query.Where(l => l.Direction == request.Direction.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(l =>
                l.Code.Contains(term)
                || l.Name.Contains(term)
                || l.NativeName.Contains(term)
                || l.CurrencyCode.Contains(term)
                || l.TimeZone.Contains(term)
                || l.DateFormat.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var locales = await query
            .OrderBy(l => l.Status == SettingStatus.Archived ? 1 : 0)
            .ThenByDescending(l => l.IsDefault)
            .ThenBy(l => l.Code)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<LocaleSettingDto>(
            locales.Select(LocaleProjection.Detail).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetLocaleQuery(Guid Id) : IQuery<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.read";
}

internal sealed class GetLocaleHandler(IApplicationDbContext db)
    : IQueryHandler<GetLocaleQuery, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        GetLocaleQuery request,
        CancellationToken cancellationToken)
    {
        var locale = await db.Set<LocaleSetting>().AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Locale", request.Id);
        return LocaleProjection.Detail(locale);
    }
}

public sealed record CreateLocaleCommand(
    string? Code,
    string? Name,
    string? NativeName,
    string? DateFormat,
    string? CurrencyCode,
    string? TimeZone,
    string? DecimalSeparator,
    string? ThousandSeparator,
    TextDirection Direction) : ICommand<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.create";
}

internal sealed class CreateLocaleValidator : AbstractValidator<CreateLocaleCommand>
{
    public CreateLocaleValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(LocaleSetting.MaxCodeLength);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LocaleSetting.MaxNameLength);
        RuleFor(x => x.NativeName).NotEmpty().MaximumLength(LocaleSetting.MaxNativeNameLength);
    }
}

internal sealed class CreateLocaleHandler(IApplicationDbContext db)
    : ICommandHandler<CreateLocaleCommand, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        CreateLocaleCommand request,
        CancellationToken cancellationToken)
    {
        var locale = LocaleSetting.Create(
            request.Code, request.Name, request.NativeName, request.DateFormat, request.CurrencyCode,
            request.TimeZone, request.DecimalSeparator, request.ThousandSeparator, request.Direction);

        var locales = db.Set<LocaleSetting>();
        if (await locales.AnyAsync(l => l.Code == locale.Code, cancellationToken))
            throw new DomainException("settings.locale.code", "A locale with this code already exists.");

        if (!await locales.AnyAsync(l => l.IsDefault, cancellationToken))
            locale.MakeDefault();

        locales.Add(locale);
        await db.SaveChangesAsync(cancellationToken);
        return LocaleProjection.Detail(locale);
    }
}

public sealed record UpdateLocaleCommand(
    Guid Id,
    string? Name,
    string? NativeName,
    string? DateFormat,
    string? CurrencyCode,
    string? TimeZone,
    string? DecimalSeparator,
    string? ThousandSeparator,
    TextDirection Direction,
    bool IsDefault) : ICommand<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.update";
}

internal sealed class UpdateLocaleValidator : AbstractValidator<UpdateLocaleCommand>
{
    public UpdateLocaleValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(LocaleSetting.MaxNameLength);
        RuleFor(x => x.NativeName).NotEmpty().MaximumLength(LocaleSetting.MaxNativeNameLength);
    }
}

internal sealed class UpdateLocaleHandler(IApplicationDbContext db)
    : ICommandHandler<UpdateLocaleCommand, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        UpdateLocaleCommand request,
        CancellationToken cancellationToken)
    {
        var locales = db.Set<LocaleSetting>();
        var locale = await locales.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Locale", request.Id);

        // Promoting a locale to default clears the previous default first so the filtered
        // unique index never sees two defaults at once.
        if (request.IsDefault && !locale.IsDefault && locale.Status == SettingStatus.Active)
        {
            var others = await locales
                .Where(l => l.IsDefault && l.Id != locale.Id)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
                other.ClearDefault();
            if (others.Count > 0)
                await db.SaveChangesAsync(cancellationToken);
        }

        locale.Update(request.Name, request.NativeName, request.DateFormat, request.CurrencyCode,
            request.TimeZone, request.DecimalSeparator, request.ThousandSeparator, request.Direction,
            request.IsDefault);
        await db.SaveChangesAsync(cancellationToken);
        return LocaleProjection.Detail(locale);
    }
}

public sealed record ArchiveLocaleCommand(Guid Id) : ICommand<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.archive";
}

internal sealed class ArchiveLocaleHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveLocaleCommand, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        ArchiveLocaleCommand request,
        CancellationToken cancellationToken)
    {
        var locale = await db.Set<LocaleSetting>()
            .FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Locale", request.Id);

        locale.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return LocaleProjection.Detail(locale);
    }
}

public sealed record RestoreLocaleCommand(Guid Id) : ICommand<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.restore";
}

internal sealed class RestoreLocaleHandler(IApplicationDbContext db)
    : ICommandHandler<RestoreLocaleCommand, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        RestoreLocaleCommand request,
        CancellationToken cancellationToken)
    {
        var locale = await db.Set<LocaleSetting>()
            .FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Locale", request.Id);

        locale.Restore();
        await db.SaveChangesAsync(cancellationToken);
        return LocaleProjection.Detail(locale);
    }
}

public sealed record MakeLocaleDefaultCommand(Guid Id) : ICommand<LocaleSettingDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.locales.default";
}

internal sealed class MakeLocaleDefaultHandler(IApplicationDbContext db)
    : ICommandHandler<MakeLocaleDefaultCommand, LocaleSettingDto>
{
    public async Task<LocaleSettingDto> Handle(
        MakeLocaleDefaultCommand request,
        CancellationToken cancellationToken)
    {
        var locales = db.Set<LocaleSetting>();
        var locale = await locales.FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Locale", request.Id);

        // Validate first (archived locales cannot become default) before touching the current default.
        if (locale.Status == SettingStatus.Archived)
            throw new DomainException("settings.locale.cannot_default",
                "Archived locales cannot be set as the default.");

        if (!locale.IsDefault)
        {
            var others = await locales
                .Where(l => l.IsDefault && l.Id != locale.Id)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
                other.ClearDefault();
            if (others.Count > 0)
                await db.SaveChangesAsync(cancellationToken);

            locale.MakeDefault();
            await db.SaveChangesAsync(cancellationToken);
        }

        return LocaleProjection.Detail(locale);
    }
}
