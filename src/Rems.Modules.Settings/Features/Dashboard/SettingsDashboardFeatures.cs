using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Settings.Features.Dashboard;

public sealed record SettingsChartPointDto(string Label, int Value);

public sealed record FeaturedLookupSetDto(
    Guid Id,
    string Code,
    string Name,
    string Module,
    string ModuleName,
    int Options,
    int ActiveOptions);

public sealed record FeaturedSequenceDto(
    Guid Id,
    string Code,
    string Name,
    string Module,
    string ModuleName,
    string Preview,
    string ResetPolicy);

public sealed record SettingsDashboardDto(
    int TotalLookupSets,
    int ActiveLookupSets,
    int ArchivedLookupSets,
    int TotalLookupOptions,
    int ActiveLookupOptions,
    int InactiveLookupOptions,
    int TotalSequences,
    int ActiveSequences,
    int ArchivedSequences,
    int TotalFields,
    int ActiveFields,
    int ArchivedFields,
    int RequiredFields,
    int TotalLocales,
    int ActiveLocales,
    int ArchivedLocales,
    int RtlLocales,
    string? DefaultLocale,
    string? DefaultLocaleName,
    DateOnly AsOf,
    IReadOnlyList<SettingsChartPointDto> LookupsByModule,
    IReadOnlyList<SettingsChartPointDto> FieldsByDataType,
    IReadOnlyList<SettingsChartPointDto> SequencesByResetPolicy,
    IReadOnlyList<SettingsChartPointDto> LocalesByDirection,
    IReadOnlyList<FeaturedLookupSetDto> FeaturedLookupSets,
    IReadOnlyList<FeaturedSequenceDto> FeaturedSequences);

public sealed record GetSettingsDashboardQuery : IQuery<SettingsDashboardDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.dashboard.read";
}

internal sealed class GetSettingsDashboardHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetSettingsDashboardQuery, SettingsDashboardDto>
{
    public async Task<SettingsDashboardDto> Handle(
        GetSettingsDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var lookupSets = await db.Set<LookupSet>().AsNoTracking()
            .Include(s => s.Options)
            .ToListAsync(cancellationToken);
        var sequences = await db.Set<NumberSequence>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var fields = await db.Set<CustomField>().AsNoTracking()
            .ToListAsync(cancellationToken);
        var locales = await db.Set<LocaleSetting>().AsNoTracking()
            .ToListAsync(cancellationToken);

        var activeSets = lookupSets.Where(s => s.Status == SettingStatus.Active).ToList();
        var activeSequences = sequences.Where(s => s.Status == SettingStatus.Active).ToList();
        var activeFields = fields.Where(f => f.Status == SettingStatus.Active).ToList();
        var activeLocales = locales.Where(l => l.Status == SettingStatus.Active).ToList();

        var allOptions = lookupSets.SelectMany(s => s.Options).ToList();
        var defaultLocale = locales.FirstOrDefault(l => l.IsDefault);

        var lookupsByModule = activeSets
            .GroupBy(s => s.Module)
            .Select(g => new SettingsChartPointDto(SettingsModules.Name(g.Key), g.Count()))
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var fieldsByDataType = Enum.GetValues<CustomFieldDataType>()
            .Select(t => new SettingsChartPointDto(
                t.ToString(),
                activeFields.Count(f => f.DataType == t)))
            .ToArray();

        var sequencesByResetPolicy = Enum.GetValues<NumberResetPolicy>()
            .Select(p => new SettingsChartPointDto(
                p.ToString(),
                activeSequences.Count(s => s.ResetPolicy == p)))
            .ToArray();

        var localesByDirection = Enum.GetValues<TextDirection>()
            .Select(d => new SettingsChartPointDto(
                d == TextDirection.Ltr ? "LTR" : "RTL",
                activeLocales.Count(l => l.Direction == d)))
            .ToArray();

        var featuredLookupSets = activeSets
            .OrderByDescending(s => s.Options.Count)
            .ThenBy(s => s.Code, StringComparer.Ordinal)
            .Take(5)
            .Select(s => new FeaturedLookupSetDto(
                s.Id,
                s.Code,
                s.Name,
                s.Module,
                SettingsModules.Name(s.Module),
                s.Options.Count,
                s.Options.Count(o => o.IsActive)))
            .ToArray();

        var featuredSequences = activeSequences
            .OrderBy(s => SettingsModules.Name(s.Module), StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Code, StringComparer.Ordinal)
            .Take(5)
            .Select(s => new FeaturedSequenceDto(
                s.Id,
                s.Code,
                s.Name,
                s.Module,
                SettingsModules.Name(s.Module),
                s.Preview(today.Year, today.Month),
                s.ResetPolicy.ToString()))
            .ToArray();

        return new SettingsDashboardDto(
            lookupSets.Count,
            activeSets.Count,
            lookupSets.Count - activeSets.Count,
            allOptions.Count,
            allOptions.Count(o => o.IsActive),
            allOptions.Count(o => !o.IsActive),
            sequences.Count,
            activeSequences.Count,
            sequences.Count - activeSequences.Count,
            fields.Count,
            activeFields.Count,
            fields.Count - activeFields.Count,
            activeFields.Count(f => f.IsRequired),
            locales.Count,
            activeLocales.Count,
            locales.Count - activeLocales.Count,
            activeLocales.Count(l => l.Direction == TextDirection.Rtl),
            defaultLocale?.Code,
            defaultLocale?.Name,
            today,
            lookupsByModule,
            fieldsByDataType,
            sequencesByResetPolicy,
            localesByDirection,
            featuredLookupSets,
            featuredSequences);
    }
}
