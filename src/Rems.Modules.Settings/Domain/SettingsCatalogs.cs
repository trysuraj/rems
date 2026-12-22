using Rems.Core.Access;

namespace Rems.Modules.Settings.Domain;

/// <summary>Module scopes a lookup set or a number sequence can be attached to.</summary>
public static class SettingsModules
{
    public static IReadOnlyList<ModuleDescriptor> All => ModuleCatalog.All;

    public static string? Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var trimmed = code.Trim();
        return ModuleCatalog.All
            .FirstOrDefault(m => m.Code.Equals(trimmed, StringComparison.OrdinalIgnoreCase))?.Code;
    }

    public static string Name(string? code) =>
        ModuleCatalog.All
            .FirstOrDefault(m => m.Code.Equals(code, StringComparison.OrdinalIgnoreCase))?.Name
        ?? code
        ?? string.Empty;
}

/// <summary>Entity types that can carry custom fields.</summary>
public static class CustomFieldEntities
{
    public static readonly IReadOnlyList<string> All =
        ["Lead", "Customer", "Property", "Contract", "Ticket", "Project", "Employee", "Asset"];

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return All.FirstOrDefault(e => e.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Catalogue of localisation formats, currencies, time zones and separators.</summary>
public static class LocalisationOptions
{
    public static readonly IReadOnlyList<string> DateFormats =
        ["dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd", "dd MMM yyyy", "dd.MM.yyyy"];

    public static readonly IReadOnlyList<string> Currencies =
        ["AED", "EUR", "GBP", "KES", "TZS", "USD", "ZAR"];

    public static readonly IReadOnlyList<string> TimeZones =
    [
        "UTC", "Africa/Dar_es_Salaam", "Africa/Nairobi", "Africa/Kampala", "Africa/Johannesburg",
        "Europe/London", "Europe/Paris", "Europe/Lisbon", "America/New_York", "Asia/Dubai"
    ];

    public static readonly IReadOnlyList<string> DecimalSeparators = [".", ","];

    public static readonly IReadOnlyList<string> ThousandSeparators = [",", ".", " ", ""];

    public static string? NormalizeDateFormat(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : DateFormats.FirstOrDefault(f => f.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? NormalizeCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : Currencies.FirstOrDefault(c => c.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? NormalizeTimeZone(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : TimeZones.FirstOrDefault(z => z.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? NormalizeDecimalSeparator(string? value) =>
        value is not null && DecimalSeparators.Contains(value.Trim()) ? value.Trim() : null;

    /// <summary>A null or blank value means "no thousand separator" and is stored as an empty string.</summary>
    public static string? NormalizeThousandSeparator(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return ThousandSeparators.Contains(value) ? value : null;
    }

    /// <summary>Normalises a BCP-47 style locale code (<c>en-gb</c> becomes <c>en-GB</c>).</summary>
    public static string NormalizeLocaleCode(string? value)
    {
        var raw = (value ?? string.Empty).Trim().Replace('_', '-');
        if (raw.Length == 0) return string.Empty;
        var parts = raw.Split('-');
        if (parts.Any(p => p.Length == 0)) return string.Empty;

        var language = parts[0].ToLowerInvariant();
        if (language.Length is < 2 or > 3 || !language.All(char.IsLetter)) return string.Empty;

        var normalized = new List<string> { language };
        for (var i = 1; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Length is < 2 or > 8 || !part.All(char.IsLetterOrDigit)) return string.Empty;
            if (part.Length == 2 && part.All(char.IsLetter))
                normalized.Add(part.ToUpperInvariant());
            else if (part.Length == 4 && part.All(char.IsLetter))
                normalized.Add(char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant());
            else
                normalized.Add(part.ToLowerInvariant());
        }

        return string.Join('-', normalized);
    }
}
