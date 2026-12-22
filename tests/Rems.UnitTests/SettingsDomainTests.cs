using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class SettingsDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    private static LookupSet NewSet(
        string code = "LEAD_SOURCE",
        string name = "Lead Sources",
        string? description = "Channels that create leads.",
        string module = "crm") =>
        LookupSet.Create(code, name, description, module);

    private static NumberSequence NewSequence(
        string code = "QUOTE_NUMBER",
        string name = "Quotation Number",
        string? description = "Numbering for quotations.",
        string module = "sales",
        string? pattern = "QT-{YYYY}-{####}",
        int nextNumber = 42,
        NumberResetPolicy resetPolicy = NumberResetPolicy.Never) =>
        NumberSequence.Create(code, name, description, module, pattern, nextNumber, resetPolicy);

    private static CustomField NewField(
        string entityType = "Lead",
        string fieldCode = "BUDGET_RANGE",
        string label = "Budget Range",
        CustomFieldDataType dataType = CustomFieldDataType.Text,
        string? description = "Indicative budget.",
        bool isRequired = false,
        int? maxLength = null,
        IReadOnlyList<string>? options = null,
        string? defaultValue = null,
        int sortOrder = 1) =>
        CustomField.Create(entityType, fieldCode, label, dataType, description, isRequired, maxLength,
            options, defaultValue, sortOrder);

    private static LocaleSetting NewLocale(
        string code = "en-GB",
        string name = "English (United Kingdom)",
        string nativeName = "English (UK)",
        string dateFormat = "dd/MM/yyyy",
        string currency = "GBP",
        string timeZone = "Europe/London",
        string decimalSeparator = ".",
        string thousandSeparator = ",",
        TextDirection direction = TextDirection.Ltr) =>
        LocaleSetting.Create(code, name, nativeName, dateFormat, currency, timeZone,
            decimalSeparator, thousandSeparator, direction);

    // ----- lookup sets -----------------------------------------------------

    [Fact]
    public void Lookup_set_create_normalises_fields_and_starts_active()
    {
        var set = NewSet(
            code: " lead_source ",
            name: " Lead Sources ",
            description: " Channels that create leads. ",
            module: " CRM ");

        Assert.Equal("LEAD_SOURCE", set.Code);
        Assert.Equal("Lead Sources", set.Name);
        Assert.Equal("Channels that create leads.", set.Description);
        Assert.Equal("crm", set.Module);
        Assert.Equal(SettingStatus.Active, set.Status);
        Assert.Null(set.ArchivedAt);
        Assert.Empty(set.Options);
        Assert.NotEqual(Guid.Empty, set.Id);
    }

    [Fact]
    public void Lookup_set_create_validates_inputs()
    {
        Assert.Equal("settings.lookup.code", Fails(() => NewSet(code: " ")).Code);
        Assert.Equal("settings.lookup.code", Fails(() => NewSet(code: "A")).Code);
        Assert.Equal("settings.lookup.code", Fails(() => NewSet(code: "1LEAD")).Code);
        Assert.Equal("settings.lookup.code", Fails(() => NewSet(code: "LEAD SOURCE")).Code);
        Assert.Equal("settings.lookup.code", Fails(() => NewSet(code: new string('A', 41))).Code);
        Assert.Equal("settings.lookup.name", Fails(() => NewSet(name: " ")).Code);
        Assert.Equal("settings.lookup.name",
            Fails(() => NewSet(name: new string('x', 101))).Code);
        Assert.Equal("settings.lookup.description",
            Fails(() => NewSet(description: new string('x', 301))).Code);
        Assert.Equal("settings.lookup.module", Fails(() => NewSet(module: "unknown")).Code);
    }

    [Fact]
    public void Lookup_set_update_changes_maintainable_fields()
    {
        var set = NewSet();

        set.Update(" Lead Channels ", " Updated description. ", "sales");

        Assert.Equal("Lead Channels", set.Name);
        Assert.Equal("Updated description.", set.Description);
        Assert.Equal("sales", set.Module);
        Assert.Equal("LEAD_SOURCE", set.Code);
    }

    [Fact]
    public void Lookup_options_are_unique_ordered_and_updatable()
    {
        var set = NewSet();

        var website = set.AddOption(" website ", " Website ", 1, true);
        var referral = set.AddOption("REFERRAL", "Customer referral", 2, true);
        set.AddOption("EVENT", "Property expo", 3, false);

        Assert.Equal("WEBSITE", website.Code);
        Assert.Equal("Website", website.Label);
        Assert.Equal(set.Id, website.SetId);
        Assert.Equal(3, set.Options.Count);
        Assert.False(set.Options[2].IsActive);

        Assert.Equal("settings.lookup.option.duplicate",
            Fails(() => set.AddOption("WEBSITE", "Duplicate", 4, true)).Code);
        Assert.Equal("settings.lookup.option.code",
            Fails(() => set.AddOption(" ", "Missing", 4, true)).Code);
        Assert.Equal("settings.lookup.option.code",
            Fails(() => set.AddOption("X", "Too short", 4, true)).Code);
        Assert.Equal("settings.lookup.option.label",
            Fails(() => set.AddOption("NEW", " ", 4, true)).Code);
        Assert.Equal("settings.lookup.option.label",
            Fails(() => set.AddOption("NEW", new string('x', 121), 4, true)).Code);
        Assert.Equal("settings.lookup.option.sort",
            Fails(() => set.AddOption("NEW", "New", -1, true)).Code);

        var updated = set.UpdateOption(referral.Id, " Referred by customer ", 5, false);
        Assert.Equal("Referred by customer", updated.Label);
        Assert.Equal(5, updated.SortOrder);
        Assert.False(updated.IsActive);
        Assert.Equal("REFERRAL", updated.Code);

        Assert.Throws<NotFoundException>(() => set.UpdateOption(Guid.NewGuid(), "Ghost", 1, true));
    }

    [Fact]
    public void Lookup_set_archive_locks_edits_and_restore_unlocks()
    {
        var set = NewSet();
        var option = set.AddOption("WEBSITE", "Website", 1, true);

        set.Archive(Now);
        Assert.Equal(SettingStatus.Archived, set.Status);
        Assert.Equal(Now, set.ArchivedAt);

        Assert.Equal("settings.lookup.locked", Fails(() => set.Update("Blocked", null, "crm")).Code);
        Assert.Equal("settings.lookup.locked",
            Fails(() => set.AddOption("REFERRAL", "Referral", 2, true)).Code);
        Assert.Equal("settings.lookup.locked",
            Fails(() => set.UpdateOption(option.Id, "Blocked", 1, true)).Code);
        Assert.Equal("settings.lookup.cannot_archive", Fails(() => set.Archive(Now)).Code);

        set.Restore();
        Assert.Equal(SettingStatus.Active, set.Status);
        Assert.Null(set.ArchivedAt);
        Assert.Equal("settings.lookup.cannot_restore", Fails(() => set.Restore()).Code);

        set.Update("Lead Channels", null, "crm");
        Assert.Equal("Lead Channels", set.Name);
    }

    // ----- number sequences ------------------------------------------------

    [Fact]
    public void Number_pattern_preview_expands_tokens_and_padding()
    {
        Assert.Equal("QT-2026-0042", NumberPattern.Preview("QT-{YYYY}-{####}", 42, 2026, 12));
        Assert.Equal("INV-202612-00137", NumberPattern.Preview("INV-{YYYY}{MM}-{#####}", 137, 2026, 12));
        Assert.Equal("PO-26-007", NumberPattern.Preview("PO-{YY}-{###}", 7, 2026, 12));
        Assert.Equal("VEN-123456", NumberPattern.Preview("VEN-{######}", 123456, 2026, 12));
    }

    [Fact]
    public void Number_pattern_validates_tokens_literals_and_padding()
    {
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate(" ")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("AB")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("-QT-{####}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT {####}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-{####")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-####}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-{#}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-{#######}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-{ZZZZ}")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NumberPattern.Validate("QT-{YYYY}")).Code);
        Assert.Equal("settings.sequence.pattern",
            Fails(() => NumberPattern.Validate("QT-{YYYY}-{YYYY}-{####}")).Code);
        Assert.Equal("settings.sequence.pattern",
            Fails(() => NumberPattern.Validate("QT-{YYYY}-{####}-{####}")).Code);
        Assert.Equal("settings.sequence.pattern",
            Fails(() => NumberPattern.Validate(new string('A', 35) + "-{####}")).Code);

        NumberPattern.Validate("QT-{YYYY}-{####}");
        NumberPattern.Validate("QT_{YY}/{MM}-{###}");
    }

    [Fact]
    public void Number_sequence_create_normalises_and_previews()
    {
        var sequence = NewSequence(
            code: " quote_number ",
            module: " SALES ",
            pattern: " qt-{yyyy}-{####} ");

        Assert.Equal("QUOTE_NUMBER", sequence.Code);
        Assert.Equal("Quotation Number", sequence.Name);
        Assert.Equal("sales", sequence.Module);
        Assert.Equal("QT-{YYYY}-{####}", sequence.Pattern);
        Assert.Equal(42, sequence.NextNumber);
        Assert.Equal(NumberResetPolicy.Never, sequence.ResetPolicy);
        Assert.Equal(SettingStatus.Active, sequence.Status);
        Assert.Equal(4, sequence.Padding());
        Assert.Equal("QT-2026-0042", sequence.Preview(2026, 12));
    }

    [Fact]
    public void Number_sequence_create_validates_inputs()
    {
        Assert.Equal("settings.sequence.code", Fails(() => NewSequence(code: " ")).Code);
        Assert.Equal("settings.sequence.code", Fails(() => NewSequence(code: "QUOTE-NUMBER")).Code);
        Assert.Equal("settings.sequence.code", Fails(() => NewSequence(code: "Q")).Code);
        Assert.Equal("settings.sequence.name", Fails(() => NewSequence(name: " ")).Code);
        Assert.Equal("settings.sequence.name",
            Fails(() => NewSequence(name: new string('x', 101))).Code);
        Assert.Equal("settings.sequence.description",
            Fails(() => NewSequence(description: new string('x', 301))).Code);
        Assert.Equal("settings.sequence.module", Fails(() => NewSequence(module: "unknown")).Code);
        Assert.Equal("settings.sequence.pattern", Fails(() => NewSequence(pattern: "QT")).Code);
        Assert.Equal("settings.sequence.next", Fails(() => NewSequence(nextNumber: 0)).Code);
        Assert.Equal("settings.sequence.next",
            Fails(() => NewSequence(nextNumber: 1_000_000_000)).Code);
        Assert.Equal("settings.sequence.reset",
            Fails(() => NewSequence(resetPolicy: (NumberResetPolicy)99)).Code);
    }

    [Fact]
    public void Number_sequence_update_and_lifecycle()
    {
        var sequence = NewSequence();

        sequence.Update("Quotation Reference", "Updated.", "sales", "Q-{YY}-{#####}", 7,
            NumberResetPolicy.Yearly);
        Assert.Equal("Quotation Reference", sequence.Name);
        Assert.Equal("Q-{YY}-{#####}", sequence.Pattern);
        Assert.Equal(7, sequence.NextNumber);
        Assert.Equal(NumberResetPolicy.Yearly, sequence.ResetPolicy);
        Assert.Equal("Q-26-00007", sequence.Preview(2026, 2));
        Assert.Equal("QUOTE_NUMBER", sequence.Code);

        sequence.Archive(Now);
        Assert.Equal(SettingStatus.Archived, sequence.Status);
        Assert.Equal(Now, sequence.ArchivedAt);
        Assert.Equal("settings.sequence.locked",
            Fails(() => sequence.Update("Blocked", null, "sales", "Q-{####}", 1,
                NumberResetPolicy.Never)).Code);
        Assert.Equal("settings.sequence.cannot_archive", Fails(() => sequence.Archive(Now)).Code);

        sequence.Restore();
        Assert.Equal(SettingStatus.Active, sequence.Status);
        Assert.Null(sequence.ArchivedAt);
        Assert.Equal("settings.sequence.cannot_restore", Fails(() => sequence.Restore()).Code);
    }

    // ----- custom fields ---------------------------------------------------

    [Fact]
    public void Custom_field_create_normalises_and_defaults_text_max_length()
    {
        var field = NewField(
            entityType: " lead ",
            fieldCode: " budget_range ",
            label: " Budget Range ",
            description: " Indicative budget band. ",
            sortOrder: 3);

        Assert.Equal("Lead", field.EntityType);
        Assert.Equal("BUDGET_RANGE", field.FieldCode);
        Assert.Equal("Budget Range", field.Label);
        Assert.Equal(CustomFieldDataType.Text, field.DataType);
        Assert.Equal("Indicative budget band.", field.Description);
        Assert.False(field.IsRequired);
        Assert.Equal(200, field.MaxLength);
        Assert.Null(field.OptionsText);
        Assert.Empty(field.OptionList());
        Assert.Equal(3, field.SortOrder);
        Assert.Equal(SettingStatus.Active, field.Status);
    }

    [Fact]
    public void Custom_field_create_validates_identity_and_text_rules()
    {
        Assert.Equal("settings.field.entity", Fails(() => NewField(entityType: "Spaceship")).Code);
        Assert.Equal("settings.field.code", Fails(() => NewField(fieldCode: " ")).Code);
        Assert.Equal("settings.field.code", Fails(() => NewField(fieldCode: "BUDGET-RANGE")).Code);
        Assert.Equal("settings.field.code", Fails(() => NewField(fieldCode: "B")).Code);
        Assert.Equal("settings.field.type", Fails(() => NewField(dataType: (CustomFieldDataType)99)).Code);
        Assert.Equal("settings.field.label", Fails(() => NewField(label: " ")).Code);
        Assert.Equal("settings.field.label", Fails(() => NewField(label: new string('x', 121))).Code);
        Assert.Equal("settings.field.description",
            Fails(() => NewField(description: new string('x', 301))).Code);
        Assert.Equal("settings.field.sort", Fails(() => NewField(sortOrder: -1)).Code);
        Assert.Equal("settings.field.sort", Fails(() => NewField(sortOrder: 10000)).Code);
        Assert.Equal("settings.field.max_length", Fails(() => NewField(maxLength: 0)).Code);
        Assert.Equal("settings.field.max_length", Fails(() => NewField(maxLength: 2001)).Code);
        Assert.Equal("settings.field.default", Fails(() => NewField(maxLength: 5, defaultValue: "123456")).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(options: ["One", "Two"])).Code);
    }

    [Fact]
    public void Custom_field_non_text_types_validate_defaults_and_lengths()
    {
        Assert.Equal("settings.field.max_length",
            Fails(() => NewField(dataType: CustomFieldDataType.Number, maxLength: 10)).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Number, options: ["One", "Two"])).Code);

        var number = NewField(dataType: CustomFieldDataType.Number, defaultValue: " 30.5 ");
        Assert.Null(number.MaxLength);
        Assert.Equal("30.5", number.DefaultValue);
        Assert.Equal("settings.field.default",
            Fails(() => NewField(dataType: CustomFieldDataType.Number, defaultValue: "abc")).Code);

        var date = NewField(dataType: CustomFieldDataType.Date, defaultValue: "2026-12-18");
        Assert.Equal("2026-12-18", date.DefaultValue);
        Assert.Equal("settings.field.default",
            Fails(() => NewField(dataType: CustomFieldDataType.Date, defaultValue: "18/12/2026")).Code);

        var boolean = NewField(dataType: CustomFieldDataType.Boolean, defaultValue: " TRUE ");
        Assert.Equal("true", boolean.DefaultValue);
        Assert.Equal("settings.field.default",
            Fails(() => NewField(dataType: CustomFieldDataType.Boolean, defaultValue: "yes")).Code);
    }

    [Fact]
    public void Custom_field_select_requires_unique_options_and_matching_default()
    {
        var options = new[] { "Under 25M", "25M - 50M", "Over 50M" };
        var field = NewField(
            dataType: CustomFieldDataType.Select,
            options: [" Under 25M ", "25M - 50M", "Over 50M"],
            defaultValue: "over 50m");

        Assert.Equal("Under 25M|25M - 50M|Over 50M", field.OptionsText);
        Assert.Equal(options, field.OptionList());
        Assert.Equal("Over 50M", field.DefaultValue);
        Assert.Null(field.MaxLength);

        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select)).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select, options: ["Only one"])).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select, options: ["One", "one"])).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select,
                options: ["One", "Two|Three"])).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select,
                options: ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
                    "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen",
                    "Eighteen", "Nineteen", "Twenty", "TwentyOne"])).Code);
        Assert.Equal("settings.field.options",
            Fails(() => NewField(dataType: CustomFieldDataType.Select,
                options: ["One", new string('x', 61)])).Code);
        Assert.Equal("settings.field.default",
            Fails(() => NewField(dataType: CustomFieldDataType.Select,
                options: ["One", "Two"], defaultValue: "Three")).Code);
    }

    [Fact]
    public void Custom_field_update_replaces_values_and_archive_locks()
    {
        var field = NewField(dataType: CustomFieldDataType.Select, options: ["One", "Two"], defaultValue: "One");

        field.Update(" Priority ", " Updated. ", true, null, ["Low", "Medium", "High"], "High", 4);
        Assert.Equal("Priority", field.Label);
        Assert.Equal("Updated.", field.Description);
        Assert.True(field.IsRequired);
        Assert.Equal("Low|Medium|High", field.OptionsText);
        Assert.Equal("High", field.DefaultValue);
        Assert.Equal(4, field.SortOrder);
        Assert.Equal("Lead", field.EntityType);
        Assert.Equal("BUDGET_RANGE", field.FieldCode);
        Assert.Equal(CustomFieldDataType.Select, field.DataType);

        field.Archive(Now);
        Assert.Equal(SettingStatus.Archived, field.Status);
        Assert.Equal(Now, field.ArchivedAt);
        Assert.Equal("settings.field.locked",
            Fails(() => field.Update("Blocked", null, false, null, null, null, 1)).Code);
        Assert.Equal("settings.field.cannot_archive", Fails(() => field.Archive(Now)).Code);

        field.Restore();
        Assert.Equal(SettingStatus.Active, field.Status);
        Assert.Null(field.ArchivedAt);
        Assert.Equal("settings.field.cannot_restore", Fails(() => field.Restore()).Code);
    }

    // ----- locales ---------------------------------------------------------

    [Fact]
    public void Locale_create_normalises_code_and_catalogue_values()
    {
        var locale = NewLocale(
            code: " en-gb ",
            name: " English (United Kingdom) ",
            nativeName: " English (UK) ",
            dateFormat: "DD/MM/YYYY",
            currency: "gbp",
            timeZone: "europe/london");

        Assert.Equal("en-GB", locale.Code);
        Assert.Equal("English (United Kingdom)", locale.Name);
        Assert.Equal("English (UK)", locale.NativeName);
        Assert.Equal("dd/MM/yyyy", locale.DateFormat);
        Assert.Equal("GBP", locale.CurrencyCode);
        Assert.Equal("Europe/London", locale.TimeZone);
        Assert.Equal(".", locale.DecimalSeparator);
        Assert.Equal(",", locale.ThousandSeparator);
        Assert.Equal(TextDirection.Ltr, locale.Direction);
        Assert.False(locale.IsDefault);
        Assert.Equal(SettingStatus.Active, locale.Status);

        Assert.Equal("sw-TZ", LocalisationOptions.NormalizeLocaleCode("sw_tz"));
        Assert.Equal("zh-Hans-CN", LocalisationOptions.NormalizeLocaleCode("ZH-hans-cn"));
        Assert.Equal(string.Empty, LocalisationOptions.NormalizeLocaleCode("e"));
        Assert.Equal(string.Empty, LocalisationOptions.NormalizeLocaleCode("en-"));
    }

    [Fact]
    public void Locale_create_validates_inputs()
    {
        Assert.Equal("settings.locale.code", Fails(() => NewLocale(code: " ")).Code);
        Assert.Equal("settings.locale.code", Fails(() => NewLocale(code: "e")).Code);
        Assert.Equal("settings.locale.name", Fails(() => NewLocale(name: " ")).Code);
        Assert.Equal("settings.locale.name",
            Fails(() => NewLocale(name: new string('x', 81))).Code);
        Assert.Equal("settings.locale.native_name", Fails(() => NewLocale(nativeName: " ")).Code);
        Assert.Equal("settings.locale.date_format", Fails(() => NewLocale(dateFormat: "yyyy/MM/dd")).Code);
        Assert.Equal("settings.locale.currency", Fails(() => NewLocale(currency: "JPY")).Code);
        Assert.Equal("settings.locale.timezone", Fails(() => NewLocale(timeZone: "Mars/Olympus")).Code);
        Assert.Equal("settings.locale.decimal", Fails(() => NewLocale(decimalSeparator: ";")).Code);
        Assert.Equal("settings.locale.thousand", Fails(() => NewLocale(thousandSeparator: ";")).Code);
        Assert.Equal("settings.locale.separators",
            Fails(() => NewLocale(decimalSeparator: ".", thousandSeparator: ".")).Code);
        Assert.Equal("settings.locale.direction",
            Fails(() => NewLocale(direction: (TextDirection)99)).Code);

        var noSeparator = NewLocale(decimalSeparator: ",", thousandSeparator: "");
        Assert.Equal(",", noSeparator.DecimalSeparator);
        Assert.Equal(string.Empty, noSeparator.ThousandSeparator);

        var rtl = NewLocale(code: "ar-AE", currency: "AED", timeZone: "Asia/Dubai",
            direction: TextDirection.Rtl);
        Assert.Equal("ar-AE", rtl.Code);
        Assert.Equal(TextDirection.Rtl, rtl.Direction);
    }

    [Fact]
    public void Locale_default_rules_protect_the_default_locale()
    {
        var english = NewLocale();
        var swahili = NewLocale(code: "sw-TZ", name: "Swahili (Tanzania)",
            nativeName: "Kiswahili (Tanzania)", currency: "TZS", timeZone: "Africa/Dar_es_Salaam");
        var french = NewLocale(code: "fr-FR", name: "French (France)",
            nativeName: "Français (France)", currency: "EUR", timeZone: "Europe/Paris",
            decimalSeparator: ",", thousandSeparator: " ");

        english.MakeDefault();
        Assert.True(english.IsDefault);
        Assert.Equal("settings.locale.default_required",
            Fails(() => english.Update(english.Name, english.NativeName, english.DateFormat,
                english.CurrencyCode, english.TimeZone, english.DecimalSeparator,
                english.ThousandSeparator, english.Direction, false)).Code);
        Assert.Equal("settings.locale.cannot_archive", Fails(() => english.Archive(Now)).Code);

        english.Update("English (UK)", "English (UK)", "dd MMM yyyy", "GBP", "Europe/London",
            ".", ",", TextDirection.Ltr, true);
        Assert.True(english.IsDefault);
        Assert.Equal("dd MMM yyyy", english.DateFormat);

        swahili.Update("Swahili (Tanzania)", "Kiswahili", "dd/MM/yyyy", "TZS",
            "Africa/Dar_es_Salaam", ".", ",", TextDirection.Ltr, true);
        Assert.True(swahili.IsDefault);

        french.Archive(Now);
        Assert.Equal(SettingStatus.Archived, french.Status);
        Assert.Equal("settings.locale.cannot_default", Fails(() => french.MakeDefault()).Code);
        Assert.Equal("settings.locale.locked",
            Fails(() => french.Update("Blocked", "Blocked", "dd/MM/yyyy", "EUR",
                "Europe/Paris", ",", " ", TextDirection.Ltr, false)).Code);
        Assert.Equal("settings.locale.cannot_archive", Fails(() => french.Archive(Now)).Code);

        french.Restore();
        Assert.Equal(SettingStatus.Active, french.Status);
        Assert.Null(french.ArchivedAt);
        Assert.Equal("settings.locale.cannot_restore", Fails(() => french.Restore()).Code);

        french.Update("French (France)", "Français", "dd/MM/yyyy", "EUR", "Europe/Paris",
            ",", " ", TextDirection.Ltr, false);
        Assert.False(french.IsDefault);
    }
}
