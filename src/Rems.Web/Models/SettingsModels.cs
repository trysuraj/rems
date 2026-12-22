namespace Rems.Web.Models;

public sealed record SettingsChartPointDto(string Label, int Value);

public sealed record SettingsOptionDto(string Code, string Name);

public sealed record SettingsCatalogDto(
    IReadOnlyList<SettingsOptionDto> Modules,
    IReadOnlyList<string> EntityTypes,
    IReadOnlyList<string> DataTypes,
    IReadOnlyList<string> ResetPolicies,
    IReadOnlyList<string> DateFormats,
    IReadOnlyList<string> TimeZones,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<string> Directions,
    IReadOnlyList<string> DecimalSeparators,
    IReadOnlyList<string> ThousandSeparators);

public sealed record LookupOptionDto(
    Guid Id,
    Guid SetId,
    string Code,
    string Label,
    int SortOrder,
    bool IsActive);

public sealed record LookupSetDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Module,
    string ModuleName,
    int TotalOptions,
    int ActiveOptions,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt,
    IReadOnlyList<LookupOptionDto> Options);

public sealed record NumberSequenceDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Module,
    string ModuleName,
    string Pattern,
    int Padding,
    int NextNumber,
    string Preview,
    string ResetPolicy,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

public sealed record CustomFieldDto(
    Guid Id,
    string EntityType,
    string FieldCode,
    string Label,
    string DataType,
    string? Description,
    bool IsRequired,
    int? MaxLength,
    IReadOnlyList<string> Options,
    string? DefaultValue,
    int SortOrder,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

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
