using System.Globalization;
using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Settings.Domain;

public enum SettingStatus { Active, Archived }

public enum NumberResetPolicy { Never, Yearly, Monthly }

public enum CustomFieldDataType { Text, Number, Date, Boolean, Select }

public enum TextDirection { Ltr, Rtl }

/// <summary>
/// A configurable list of options shared by a module (for example lead sources or payment
/// methods). A set is uniquely identified by its immutable code and owns an ordered list of
/// options. Active sets can be edited and archived; archived sets are locked until restored.
/// </summary>
public sealed class LookupSet : AggregateRoot
{
    public const int MaxCodeLength = 40;
    public const int MinCodeLength = 2;
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 300;
    public const int MaxModuleLength = 40;
    public const int MaxOptionCodeLength = 40;
    public const int MinOptionCodeLength = 2;
    public const int MaxOptionLabelLength = 120;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Module { get; set; } = "core";
    public SettingStatus Status { get; set; } = SettingStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }
    public List<LookupOption> Options { get; set; } = [];

    public static LookupSet Create(string? code, string? name, string? description, string? module)
    {
        var normalizedCode = SettingsRules.CleanCode(code);
        if (string.IsNullOrWhiteSpace(normalizedCode))
            throw new DomainException("settings.lookup.code", "A lookup set code is required.");
        if (!SettingsRules.IsCode(normalizedCode, MinCodeLength, MaxCodeLength))
            throw new DomainException("settings.lookup.code",
                "The lookup set code must start with a letter and contain only letters, digits, dashes or underscores.");

        var normalizedModule = SettingsModules.Normalize(module);
        if (normalizedModule is null)
            throw new DomainException("settings.lookup.module", "Select a valid module for the lookup set.");

        ValidateText(name, description);

        return new LookupSet
        {
            Code = normalizedCode,
            Name = name!.Trim(),
            Description = SettingsRules.CleanOptional(description),
            Module = normalizedModule,
            Status = SettingStatus.Active
        };
    }

    public void Update(string? name, string? description, string? module)
    {
        EnsureEditable();

        var normalizedModule = SettingsModules.Normalize(module);
        if (normalizedModule is null)
            throw new DomainException("settings.lookup.module", "Select a valid module for the lookup set.");

        ValidateText(name, description);

        Name = name!.Trim();
        Description = SettingsRules.CleanOptional(description);
        Module = normalizedModule;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != SettingStatus.Active)
            throw new DomainException("settings.lookup.cannot_archive", "Only active lookup sets can be archived.");

        Status = SettingStatus.Archived;
        ArchivedAt = now;
    }

    public void Restore()
    {
        if (Status != SettingStatus.Archived)
            throw new DomainException("settings.lookup.cannot_restore", "Only archived lookup sets can be restored.");

        Status = SettingStatus.Active;
        ArchivedAt = null;
    }

    public LookupOption AddOption(string? code, string? label, int sortOrder, bool isActive)
    {
        EnsureEditable();

        var normalizedCode = SettingsRules.CleanCode(code);
        if (string.IsNullOrWhiteSpace(normalizedCode))
            throw new DomainException("settings.lookup.option.code", "An option code is required.");
        if (!SettingsRules.IsCode(normalizedCode, MinOptionCodeLength, MaxOptionCodeLength))
            throw new DomainException("settings.lookup.option.code",
                "The option code must start with a letter and contain only letters, digits, dashes or underscores.");
        if (Options.Any(o => o.Code.Equals(normalizedCode, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("settings.lookup.option.duplicate",
                "An option with this code already exists in the lookup set.");

        ValidateOption(label, sortOrder);

        var option = LookupOption.Create(Id, normalizedCode, label!.Trim(), sortOrder, isActive);
        Options.Add(option);
        return option;
    }

    public LookupOption UpdateOption(Guid optionId, string? label, int sortOrder, bool isActive)
    {
        EnsureEditable();

        var option = Options.FirstOrDefault(o => o.Id == optionId)
            ?? throw new NotFoundException("Lookup option", optionId);

        ValidateOption(label, sortOrder);
        option.Update(label!.Trim(), sortOrder, isActive);
        return option;
    }

    private void EnsureEditable()
    {
        if (Status == SettingStatus.Archived)
            throw new DomainException("settings.lookup.locked",
                "Archived lookup sets must be restored before editing.");
    }

    private static void ValidateText(string? name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("settings.lookup.name", "A lookup set name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("settings.lookup.name",
                $"The lookup set name must be {MaxNameLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("settings.lookup.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
    }

    private static void ValidateOption(string? label, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("settings.lookup.option.label", "An option label is required.");
        if (label.Trim().Length > MaxOptionLabelLength)
            throw new DomainException("settings.lookup.option.label",
                $"The option label must be {MaxOptionLabelLength} characters or fewer.");
        if (sortOrder < 0)
            throw new DomainException("settings.lookup.option.sort", "Sort order cannot be negative.");
    }
}

/// <summary>An ordered selectable value that belongs to a lookup set.</summary>
public sealed class LookupOption : Entity
{
    public Guid SetId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    internal static LookupOption Create(Guid setId, string code, string label, int sortOrder, bool isActive) =>
        new()
        {
            SetId = setId,
            Code = code,
            Label = label,
            SortOrder = sortOrder,
            IsActive = isActive
        };

    internal void Update(string label, int sortOrder, bool isActive)
    {
        Label = label;
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}

/// <summary>
/// A configurable document numbering pattern. The pattern contains literal text and the tokens
/// <c>{YYYY}</c>, <c>{YY}</c>, <c>{MM}</c> and a single number token such as <c>{####}</c>. Active
/// sequences can be edited and archived; archived sequences are locked until restored.
/// </summary>
public sealed class NumberSequence : AggregateRoot
{
    public const int MaxCodeLength = 40;
    public const int MinCodeLength = 2;
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 300;
    public const int MaxModuleLength = 40;
    public const int MaxNextNumber = 999_999_999;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Module { get; set; } = "core";
    public string Pattern { get; set; } = string.Empty;
    public int NextNumber { get; set; } = 1;
    public NumberResetPolicy ResetPolicy { get; set; } = NumberResetPolicy.Never;
    public SettingStatus Status { get; set; } = SettingStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }

    public static NumberSequence Create(
        string? code,
        string? name,
        string? description,
        string? module,
        string? pattern,
        int nextNumber,
        NumberResetPolicy resetPolicy)
    {
        var normalizedCode = SettingsRules.CleanCode(code);
        if (string.IsNullOrWhiteSpace(normalizedCode))
            throw new DomainException("settings.sequence.code", "A sequence code is required.");
        if (!SettingsRules.IsStrictCode(normalizedCode, MinCodeLength, MaxCodeLength))
            throw new DomainException("settings.sequence.code",
                "The sequence code must start with a letter and contain only letters, digits or underscores.");

        Validate(name, description, module, pattern, nextNumber, resetPolicy);

        return new NumberSequence
        {
            Code = normalizedCode,
            Name = name!.Trim(),
            Description = SettingsRules.CleanOptional(description),
            Module = SettingsModules.Normalize(module)!,
            Pattern = NumberPattern.NormalizeValidated(pattern),
            NextNumber = nextNumber,
            ResetPolicy = resetPolicy,
            Status = SettingStatus.Active
        };
    }

    public void Update(
        string? name,
        string? description,
        string? module,
        string? pattern,
        int nextNumber,
        NumberResetPolicy resetPolicy)
    {
        EnsureEditable();
        Validate(name, description, module, pattern, nextNumber, resetPolicy);

        Name = name!.Trim();
        Description = SettingsRules.CleanOptional(description);
        Module = SettingsModules.Normalize(module)!;
        Pattern = NumberPattern.NormalizeValidated(pattern);
        NextNumber = nextNumber;
        ResetPolicy = resetPolicy;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != SettingStatus.Active)
            throw new DomainException("settings.sequence.cannot_archive", "Only active sequences can be archived.");

        Status = SettingStatus.Archived;
        ArchivedAt = now;
    }

    public void Restore()
    {
        if (Status != SettingStatus.Archived)
            throw new DomainException("settings.sequence.cannot_restore", "Only archived sequences can be restored.");

        Status = SettingStatus.Active;
        ArchivedAt = null;
    }

    public int Padding() => NumberPattern.Padding(Pattern);

    public string Preview(int year, int month) => NumberPattern.Preview(Pattern, NextNumber, year, month);

    private void EnsureEditable()
    {
        if (Status == SettingStatus.Archived)
            throw new DomainException("settings.sequence.locked",
                "Archived number sequences must be restored before editing.");
    }

    private static void Validate(
        string? name,
        string? description,
        string? module,
        string? pattern,
        int nextNumber,
        NumberResetPolicy resetPolicy)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("settings.sequence.name", "A sequence name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("settings.sequence.name",
                $"The sequence name must be {MaxNameLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("settings.sequence.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (SettingsModules.Normalize(module) is null)
            throw new DomainException("settings.sequence.module", "Select a valid module for the number sequence.");
        _ = NumberPattern.NormalizeValidated(pattern);
        if (nextNumber is < 1 or > MaxNextNumber)
            throw new DomainException("settings.sequence.next",
                $"The next number must be between 1 and {MaxNextNumber:N0}.");
        if (!Enum.IsDefined(resetPolicy))
            throw new DomainException("settings.sequence.reset", "Select a valid reset policy.");
    }
}

/// <summary>
/// A custom field definition that extends one entity type with an additional value. The entity
/// type, field code and data type are fixed at creation; the label, rules, options and default
/// can be maintained while the field is active. Archived fields are locked until restored.
/// </summary>
public sealed class CustomField : AggregateRoot
{
    public const int MaxFieldCodeLength = 40;
    public const int MinFieldCodeLength = 2;
    public const int MaxEntityLength = 40;
    public const int MaxLabelLength = 120;
    public const int MaxDescriptionLength = 300;
    public const int MaxOptionLength = 60;
    public const int MinOptions = 2;
    public const int MaxOptions = 20;
    public const int MaxOptionsTextLength = 1220;
    public const int MinTextLength = 1;
    public const int MaxTextLengthLimit = 2000;
    public const int DefaultTextLength = 200;
    public const int MaxDefaultLength = 200;
    public const int MaxSortOrder = 9999;

    public string EntityType { get; set; } = string.Empty;
    public string FieldCode { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public CustomFieldDataType DataType { get; set; } = CustomFieldDataType.Text;
    public string? Description { get; set; }
    public bool IsRequired { get; set; }
    public int? MaxLength { get; set; }
    /// <summary>Select options joined by a pipe character; null for other data types.</summary>
    public string? OptionsText { get; set; }
    public string? DefaultValue { get; set; }
    public int SortOrder { get; set; }
    public SettingStatus Status { get; set; } = SettingStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }

    public static CustomField Create(
        string? entityType,
        string? fieldCode,
        string? label,
        CustomFieldDataType dataType,
        string? description,
        bool isRequired,
        int? maxLength,
        IReadOnlyList<string>? options,
        string? defaultValue,
        int sortOrder)
    {
        var normalizedEntity = CustomFieldEntities.Normalize(entityType);
        if (normalizedEntity is null)
            throw new DomainException("settings.field.entity", "Select a valid entity for the custom field.");

        var normalizedCode = SettingsRules.CleanCode(fieldCode);
        if (string.IsNullOrWhiteSpace(normalizedCode))
            throw new DomainException("settings.field.code", "A field code is required.");
        if (!SettingsRules.IsStrictCode(normalizedCode, MinFieldCodeLength, MaxFieldCodeLength))
            throw new DomainException("settings.field.code",
                "The field code must start with a letter and contain only letters, digits or underscores.");
        if (!Enum.IsDefined(dataType))
            throw new DomainException("settings.field.type", "Select a valid field data type.");

        var field = new CustomField
        {
            EntityType = normalizedEntity,
            FieldCode = normalizedCode,
            DataType = dataType,
            Status = SettingStatus.Active
        };
        field.SetValues(label, description, isRequired, maxLength, options, defaultValue, sortOrder);
        return field;
    }

    public void Update(
        string? label,
        string? description,
        bool isRequired,
        int? maxLength,
        IReadOnlyList<string>? options,
        string? defaultValue,
        int sortOrder)
    {
        if (Status == SettingStatus.Archived)
            throw new DomainException("settings.field.locked",
                "Archived custom fields must be restored before editing.");

        SetValues(label, description, isRequired, maxLength, options, defaultValue, sortOrder);
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != SettingStatus.Active)
            throw new DomainException("settings.field.cannot_archive", "Only active custom fields can be archived.");

        Status = SettingStatus.Archived;
        ArchivedAt = now;
    }

    public void Restore()
    {
        if (Status != SettingStatus.Archived)
            throw new DomainException("settings.field.cannot_restore", "Only archived custom fields can be restored.");

        Status = SettingStatus.Active;
        ArchivedAt = null;
    }

    public IReadOnlyList<string> OptionList() =>
        string.IsNullOrEmpty(OptionsText)
            ? []
            : OptionsText.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void SetValues(
        string? label,
        string? description,
        bool isRequired,
        int? maxLength,
        IReadOnlyList<string>? options,
        string? defaultValue,
        int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("settings.field.label", "A field label is required.");
        if (label.Trim().Length > MaxLabelLength)
            throw new DomainException("settings.field.label",
                $"The field label must be {MaxLabelLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("settings.field.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (sortOrder is < 0 or > MaxSortOrder)
            throw new DomainException("settings.field.sort",
                $"Sort order must be between 0 and {MaxSortOrder:N0}.");

        int? normalizedMaxLength = null;
        if (DataType == CustomFieldDataType.Text)
        {
            normalizedMaxLength = maxLength ?? DefaultTextLength;
            if (normalizedMaxLength is < MinTextLength or > MaxTextLengthLimit)
                throw new DomainException("settings.field.max_length",
                    $"Maximum length must be between {MinTextLength} and {MaxTextLengthLimit:N0} characters.");
        }
        else if (maxLength.HasValue)
        {
            throw new DomainException("settings.field.max_length",
                "Maximum length only applies to text fields.");
        }

        var optionList = NormalizeOptions(DataType, options);
        var normalizedDefault = NormalizeDefault(DataType, defaultValue, normalizedMaxLength, optionList);

        Label = label.Trim();
        Description = SettingsRules.CleanOptional(description);
        IsRequired = isRequired;
        MaxLength = normalizedMaxLength;
        OptionsText = optionList.Count == 0 ? null : string.Join('|', optionList);
        DefaultValue = normalizedDefault;
        SortOrder = sortOrder;
    }

    private static List<string> NormalizeOptions(CustomFieldDataType dataType, IReadOnlyList<string>? options)
    {
        var supplied = (options ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim())
            .ToArray();

        if (dataType != CustomFieldDataType.Select)
        {
            if (supplied.Length > 0)
                throw new DomainException("settings.field.options", "Options are only allowed for select fields.");
            return [];
        }

        if (supplied.Length < MinOptions)
            throw new DomainException("settings.field.options", "Add at least two options for a select field.");
        if (supplied.Length > MaxOptions)
            throw new DomainException("settings.field.options",
                $"A select field can have at most {MaxOptions} options.");

        var cleaned = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var option in supplied)
        {
            if (option.Length > MaxOptionLength)
                throw new DomainException("settings.field.options",
                    $"Each option must be {MaxOptionLength} characters or fewer.");
            if (option.Contains('|') || option.Contains('\n') || option.Contains('\r'))
                throw new DomainException("settings.field.options",
                    "Options cannot contain a pipe character or line breaks.");
            if (!seen.Add(option))
                throw new DomainException("settings.field.options", "Options must be unique.");
            cleaned.Add(option);
        }

        if (cleaned.Count < MinOptions)
            throw new DomainException("settings.field.options", "Add at least two options for a select field.");
        return cleaned;
    }

    private static string? NormalizeDefault(
        CustomFieldDataType dataType,
        string? defaultValue,
        int? maxLength,
        IReadOnlyList<string> options)
    {
        var cleaned = SettingsRules.CleanOptional(defaultValue);
        if (dataType == CustomFieldDataType.Text)
        {
            var limit = maxLength ?? DefaultTextLength;
            if (cleaned is not null && cleaned.Length > limit)
                throw new DomainException("settings.field.default",
                    $"The default value must be {limit} characters or fewer.");
            return cleaned;
        }

        if (cleaned is null) return null;

        switch (dataType)
        {
            case CustomFieldDataType.Number:
                if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                    throw new DomainException("settings.field.default", "The default value must be a valid number.");
                return cleaned;
            case CustomFieldDataType.Date:
                if (!DateOnly.TryParseExact(cleaned, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out _))
                    throw new DomainException("settings.field.default",
                        "The default value must be a date in yyyy-MM-dd format.");
                return cleaned;
            case CustomFieldDataType.Boolean:
                if (cleaned.Equals("true", StringComparison.OrdinalIgnoreCase)) return "true";
                if (cleaned.Equals("false", StringComparison.OrdinalIgnoreCase)) return "false";
                throw new DomainException("settings.field.default", "The default value must be true or false.");
            case CustomFieldDataType.Select:
                var match = options.FirstOrDefault(o => o.Equals(cleaned, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                    throw new DomainException("settings.field.default",
                        "The default value must be one of the field options.");
                return match;
            default:
                return cleaned;
        }
    }
}

/// <summary>
/// A locale supported by the platform: display names, date and number formatting, currency,
/// time zone and text direction. Exactly one active locale is the default; the default cannot
/// be archived or cleared until another locale is made default. Archived locales are locked.
/// </summary>
public sealed class LocaleSetting : AggregateRoot
{
    public const int MaxCodeLength = 16;
    public const int MaxNameLength = 80;
    public const int MaxNativeNameLength = 80;
    public const int MaxDateFormatLength = 20;
    public const int MaxCurrencyLength = 8;
    public const int MaxTimeZoneLength = 64;
    public const int MaxSeparatorLength = 4;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NativeName { get; set; } = string.Empty;
    public string DateFormat { get; set; } = "dd/MM/yyyy";
    public string CurrencyCode { get; set; } = "USD";
    public string TimeZone { get; set; } = "UTC";
    public string DecimalSeparator { get; set; } = ".";
    public string ThousandSeparator { get; set; } = ",";
    public TextDirection Direction { get; set; } = TextDirection.Ltr;
    public bool IsDefault { get; set; }
    public SettingStatus Status { get; set; } = SettingStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }

    public static LocaleSetting Create(
        string? code,
        string? name,
        string? nativeName,
        string? dateFormat,
        string? currencyCode,
        string? timeZone,
        string? decimalSeparator,
        string? thousandSeparator,
        TextDirection direction)
    {
        var normalizedCode = LocalisationOptions.NormalizeLocaleCode(code);
        if (normalizedCode.Length == 0 || normalizedCode.Length > MaxCodeLength)
            throw new DomainException("settings.locale.code",
                "Enter a valid locale code such as en-GB or sw-TZ.");

        Validate(name, nativeName, dateFormat, currencyCode, timeZone, decimalSeparator,
            thousandSeparator, direction);

        return new LocaleSetting
        {
            Code = normalizedCode,
            Name = name!.Trim(),
            NativeName = nativeName!.Trim(),
            DateFormat = LocalisationOptions.NormalizeDateFormat(dateFormat)!,
            CurrencyCode = LocalisationOptions.NormalizeCurrency(currencyCode)!,
            TimeZone = LocalisationOptions.NormalizeTimeZone(timeZone)!,
            DecimalSeparator = LocalisationOptions.NormalizeDecimalSeparator(decimalSeparator)!,
            ThousandSeparator = LocalisationOptions.NormalizeThousandSeparator(thousandSeparator)!,
            Direction = direction,
            Status = SettingStatus.Active
        };
    }

    public void Update(
        string? name,
        string? nativeName,
        string? dateFormat,
        string? currencyCode,
        string? timeZone,
        string? decimalSeparator,
        string? thousandSeparator,
        TextDirection direction,
        bool isDefault)
    {
        if (Status == SettingStatus.Archived)
            throw new DomainException("settings.locale.locked",
                "Archived locales must be restored before editing.");

        Validate(name, nativeName, dateFormat, currencyCode, timeZone, decimalSeparator,
            thousandSeparator, direction);
        SetDefaultFlag(isDefault);

        Name = name!.Trim();
        NativeName = nativeName!.Trim();
        DateFormat = LocalisationOptions.NormalizeDateFormat(dateFormat)!;
        CurrencyCode = LocalisationOptions.NormalizeCurrency(currencyCode)!;
        TimeZone = LocalisationOptions.NormalizeTimeZone(timeZone)!;
        DecimalSeparator = LocalisationOptions.NormalizeDecimalSeparator(decimalSeparator)!;
        ThousandSeparator = LocalisationOptions.NormalizeThousandSeparator(thousandSeparator)!;
        Direction = direction;
    }

    public void MakeDefault()
    {
        if (Status == SettingStatus.Archived)
            throw new DomainException("settings.locale.cannot_default",
                "Archived locales cannot be set as the default.");

        IsDefault = true;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != SettingStatus.Active)
            throw new DomainException("settings.locale.cannot_archive", "Only active locales can be archived.");
        if (IsDefault)
            throw new DomainException("settings.locale.cannot_archive",
                "The default locale cannot be archived. Choose another default locale first.");

        Status = SettingStatus.Archived;
        ArchivedAt = now;
    }

    public void Restore()
    {
        if (Status != SettingStatus.Archived)
            throw new DomainException("settings.locale.cannot_restore", "Only archived locales can be restored.");

        Status = SettingStatus.Active;
        ArchivedAt = null;
    }

    internal void ClearDefault() => IsDefault = false;

    private void SetDefaultFlag(bool isDefault)
    {
        if (!isDefault && IsDefault)
            throw new DomainException("settings.locale.default_required",
                "Set another locale as default before clearing this one.");
        IsDefault = isDefault || IsDefault;
    }

    private static void Validate(
        string? name,
        string? nativeName,
        string? dateFormat,
        string? currencyCode,
        string? timeZone,
        string? decimalSeparator,
        string? thousandSeparator,
        TextDirection direction)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("settings.locale.name", "A locale name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("settings.locale.name",
                $"The locale name must be {MaxNameLength} characters or fewer.");
        if (string.IsNullOrWhiteSpace(nativeName))
            throw new DomainException("settings.locale.native_name", "A native name is required.");
        if (nativeName.Trim().Length > MaxNativeNameLength)
            throw new DomainException("settings.locale.native_name",
                $"The native name must be {MaxNativeNameLength} characters or fewer.");
        if (LocalisationOptions.NormalizeDateFormat(dateFormat) is null)
            throw new DomainException("settings.locale.date_format", "Select a valid date format.");
        if (LocalisationOptions.NormalizeCurrency(currencyCode) is null)
            throw new DomainException("settings.locale.currency", "Select a valid currency code.");
        if (LocalisationOptions.NormalizeTimeZone(timeZone) is null)
            throw new DomainException("settings.locale.timezone", "Select a valid time zone.");

        var decimalSeparatorValue = LocalisationOptions.NormalizeDecimalSeparator(decimalSeparator);
        if (decimalSeparatorValue is null)
            throw new DomainException("settings.locale.decimal", "Select a valid decimal separator.");
        var thousandSeparatorValue = LocalisationOptions.NormalizeThousandSeparator(thousandSeparator);
        if (thousandSeparatorValue is null)
            throw new DomainException("settings.locale.thousand", "Select a valid thousand separator.");
        if (thousandSeparatorValue.Length > 0 && thousandSeparatorValue == decimalSeparatorValue)
            throw new DomainException("settings.locale.separators",
                "Decimal and thousand separators must differ.");
        if (!Enum.IsDefined(direction))
            throw new DomainException("settings.locale.direction", "Select a valid text direction.");
    }
}
