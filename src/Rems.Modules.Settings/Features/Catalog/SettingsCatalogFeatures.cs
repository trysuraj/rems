using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Messaging;

namespace Rems.Modules.Settings.Features.Catalog;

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

/// <summary>Static option lists used by the Settings forms; available to any user with the module.</summary>
public sealed record GetSettingsCatalogQuery : IQuery<SettingsCatalogDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
}

internal sealed class GetSettingsCatalogHandler : IQueryHandler<GetSettingsCatalogQuery, SettingsCatalogDto>
{
    public Task<SettingsCatalogDto> Handle(GetSettingsCatalogQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new SettingsCatalogDto(
            SettingsModules.All.Select(m => new SettingsOptionDto(m.Code, m.Name)).ToArray(),
            CustomFieldEntities.All,
            Enum.GetNames<CustomFieldDataType>(),
            Enum.GetNames<NumberResetPolicy>(),
            LocalisationOptions.DateFormats,
            LocalisationOptions.TimeZones,
            LocalisationOptions.Currencies,
            Enum.GetNames<TextDirection>(),
            LocalisationOptions.DecimalSeparators,
            LocalisationOptions.ThousandSeparators));
}
