using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Reports.Domain;

public enum KpiStatus { Active, Archived }

public enum TargetDirection { HigherIsBetter, LowerIsBetter }

public enum SavedViewStatus { Active, Archived }

public enum ExportFormat { Csv, Excel }

public enum ScheduleFrequency { Daily, Weekly, Monthly }

public enum ScheduleStatus { Active, Paused }

public static class KpiCategories
{
    public static readonly IReadOnlyList<string> All =
        ["Sales", "Finance", "Operations", "Customer", "Marketing", "People"];

    public static string? Normalize(string? category) =>
        string.IsNullOrWhiteSpace(category)
            ? null
            : All.FirstOrDefault(c => c.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// A KPI definition in the KPI library. Each KPI tracks one catalogue metric against an
/// optional target and direction; health is always evaluated live from the operational data.
/// Active KPIs can be edited and archived; archived KPIs must be reactivated before editing.
/// Codes are generated as KPI-YYYY-####.
/// </summary>
public sealed class KpiDefinition : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxNameLength = 120;
    public const int MaxCategoryLength = 60;
    public const int MaxDescriptionLength = 400;

    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Sales";
    public string? Description { get; set; }
    public string Metric { get; set; } = string.Empty;
    public TargetDirection Direction { get; set; } = TargetDirection.HigherIsBetter;
    public decimal? TargetValue { get; set; }
    public KpiStatus Status { get; set; } = KpiStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }

    public static KpiDefinition Create(
        string number,
        string name,
        string category,
        string? description,
        string metric,
        TargetDirection direction,
        decimal? targetValue)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("reports.kpi.number", "A KPI number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("reports.kpi.number",
                $"The KPI number must be {MaxNumberLength} characters or fewer.");

        Validate(name, category, description, metric, direction, targetValue);

        return new KpiDefinition
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Category = KpiCategories.Normalize(category)!,
            Description = Clean(description),
            Metric = MetricCatalog.Normalize(metric)!,
            Direction = direction,
            TargetValue = targetValue,
            Status = KpiStatus.Active
        };
    }

    public void Update(
        string name,
        string category,
        string? description,
        string metric,
        TargetDirection direction,
        decimal? targetValue)
    {
        if (Status == KpiStatus.Archived)
            throw new DomainException("reports.kpi.locked",
                "Archived KPIs must be reactivated before editing.");

        Validate(name, category, description, metric, direction, targetValue);

        Name = name.Trim();
        Category = KpiCategories.Normalize(category)!;
        Description = Clean(description);
        Metric = MetricCatalog.Normalize(metric)!;
        Direction = direction;
        TargetValue = targetValue;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != KpiStatus.Active)
            throw new DomainException("reports.kpi.cannot_archive", "Only active KPIs can be archived.");

        Status = KpiStatus.Archived;
        ArchivedAt = now;
    }

    public void Reactivate()
    {
        if (Status != KpiStatus.Archived)
            throw new DomainException("reports.kpi.cannot_reactivate", "Only archived KPIs can be reactivated.");

        Status = KpiStatus.Active;
        ArchivedAt = null;
    }

    public string Health(decimal? currentValue)
    {
        if (TargetValue is null || currentValue is null) return "No target";
        var onTrack = Direction == TargetDirection.HigherIsBetter
            ? currentValue.Value >= TargetValue.Value
            : currentValue.Value <= TargetValue.Value;
        return onTrack ? "On track" : "Off track";
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Validate(
        string name,
        string category,
        string? description,
        string metric,
        TargetDirection direction,
        decimal? targetValue)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("reports.kpi.name", "A KPI name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("reports.kpi.name",
                $"The KPI name must be {MaxNameLength} characters or fewer.");
        if (KpiCategories.Normalize(category) is null)
            throw new DomainException("reports.kpi.category", "Select a valid KPI category.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("reports.kpi.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (MetricCatalog.Normalize(metric) is null)
            throw new DomainException("reports.kpi.metric", "Select a valid KPI metric.");
        if (!Enum.IsDefined(direction))
            throw new DomainException("reports.kpi.direction", "Select a valid target direction.");
        if (targetValue is < 0)
            throw new DomainException("reports.kpi.target", "Target value must be zero or greater.");
    }
}

/// <summary>
/// A saved report view: a named, reusable query over one catalogue dataset. Views can be
/// shared with other report users and archived; archived views must be restored before editing.
/// Codes are generated as RPT-YYYY-####.
/// </summary>
public sealed class SavedReportView : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxNameLength = 120;
    public const int MaxDescriptionLength = 400;
    public const int MaxOwnerLength = 120;

    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Dataset { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public bool IsShared { get; set; }
    public SavedViewStatus Status { get; set; } = SavedViewStatus.Active;
    public DateTimeOffset? ArchivedAt { get; set; }

    public static SavedReportView Create(
        string number,
        string name,
        string? description,
        string dataset,
        string owner,
        bool isShared)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("reports.view.number", "A saved view number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("reports.view.number",
                $"The saved view number must be {MaxNumberLength} characters or fewer.");

        Validate(name, description, dataset, owner);

        return new SavedReportView
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = KpiDefinition.Clean(description),
            Dataset = DatasetCatalog.Normalize(dataset)!,
            Owner = owner.Trim(),
            IsShared = isShared,
            Status = SavedViewStatus.Active
        };
    }

    public void Update(
        string name,
        string? description,
        string dataset,
        string owner,
        bool isShared)
    {
        if (Status == SavedViewStatus.Archived)
            throw new DomainException("reports.view.locked",
                "Archived saved views must be restored before editing.");

        Validate(name, description, dataset, owner);

        Name = name.Trim();
        Description = KpiDefinition.Clean(description);
        Dataset = DatasetCatalog.Normalize(dataset)!;
        Owner = owner.Trim();
        IsShared = isShared;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != SavedViewStatus.Active)
            throw new DomainException("reports.view.cannot_archive", "Only active saved views can be archived.");

        Status = SavedViewStatus.Archived;
        ArchivedAt = now;
    }

    public void Restore()
    {
        if (Status != SavedViewStatus.Archived)
            throw new DomainException("reports.view.cannot_restore", "Only archived saved views can be restored.");

        Status = SavedViewStatus.Active;
        ArchivedAt = null;
    }

    private static void Validate(string name, string? description, string dataset, string owner)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("reports.view.name", "A saved view name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("reports.view.name",
                $"The saved view name must be {MaxNameLength} characters or fewer.");
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            throw new DomainException("reports.view.description",
                $"The description must be {MaxDescriptionLength} characters or fewer.");
        if (DatasetCatalog.Normalize(dataset) is null)
            throw new DomainException("reports.view.dataset", "Select a valid report dataset.");
        if (string.IsNullOrWhiteSpace(owner))
            throw new DomainException("reports.view.owner", "An owner is required.");
        if (owner.Trim().Length > MaxOwnerLength)
            throw new DomainException("reports.view.owner",
                $"The owner must be {MaxOwnerLength} characters or fewer.");
    }
}

/// <summary>
/// A scheduled export of a catalogue dataset to a set of recipients. Active schedules carry
/// a next run date computed from their frequency; pausing clears it and resuming recomputes it.
/// Running a schedule captures an immutable snapshot in the run history.
/// Codes are generated as EXP-YYYY-####.
/// </summary>
public sealed class ReportSchedule : AggregateRoot
{
    public const int MaxNumberLength = 24;
    public const int MaxNameLength = 120;
    public const int MaxRecipientsLength = 400;

    public string Number { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Dataset { get; set; } = string.Empty;
    public ExportFormat Format { get; set; } = ExportFormat.Csv;
    public ScheduleFrequency Frequency { get; set; } = ScheduleFrequency.Weekly;
    public string Recipients { get; set; } = string.Empty;
    public ScheduleStatus Status { get; set; } = ScheduleStatus.Active;
    public DateTimeOffset? NextRunAt { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }

    public static ReportSchedule Create(
        string number,
        string name,
        string dataset,
        ExportFormat format,
        ScheduleFrequency frequency,
        string recipients,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("reports.schedule.number", "A schedule number is required.");
        if (number.Trim().Length > MaxNumberLength)
            throw new DomainException("reports.schedule.number",
                $"The schedule number must be {MaxNumberLength} characters or fewer.");

        Validate(name, dataset, format, frequency, recipients);

        return new ReportSchedule
        {
            Number = number.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Dataset = DatasetCatalog.Normalize(dataset)!,
            Format = format,
            Frequency = frequency,
            Recipients = NormalizeRecipients(recipients),
            Status = ScheduleStatus.Active,
            NextRunAt = NextOccurrence(frequency, now)
        };
    }

    public void Update(
        string name,
        string dataset,
        ExportFormat format,
        ScheduleFrequency frequency,
        string recipients,
        DateTimeOffset now)
    {
        Validate(name, dataset, format, frequency, recipients);

        var frequencyChanged = Frequency != frequency;

        Name = name.Trim();
        Dataset = DatasetCatalog.Normalize(dataset)!;
        Format = format;
        Frequency = frequency;
        Recipients = NormalizeRecipients(recipients);

        if (Status == ScheduleStatus.Active && frequencyChanged)
            NextRunAt = NextOccurrence(frequency, now);
    }

    public void Pause()
    {
        if (Status != ScheduleStatus.Active)
            throw new DomainException("reports.schedule.cannot_pause", "Only active schedules can be paused.");

        Status = ScheduleStatus.Paused;
        NextRunAt = null;
    }

    public void Resume(DateTimeOffset now)
    {
        if (Status != ScheduleStatus.Paused)
            throw new DomainException("reports.schedule.cannot_resume", "Only paused schedules can be resumed.");

        Status = ScheduleStatus.Active;
        NextRunAt = NextOccurrence(Frequency, now);
    }

    public void MarkRun(DateTimeOffset now)
    {
        LastRunAt = now;
        if (Status == ScheduleStatus.Active && NextRunAt is null)
            NextRunAt = NextOccurrence(Frequency, now);
    }

    public static DateTimeOffset NextOccurrence(ScheduleFrequency frequency, DateTimeOffset from) => frequency switch
    {
        ScheduleFrequency.Daily => from.AddDays(1),
        ScheduleFrequency.Weekly => from.AddDays(7),
        ScheduleFrequency.Monthly => from.AddMonths(1),
        _ => throw new DomainException("reports.schedule.frequency", "Select a valid schedule frequency.")
    };

    public static string[] SplitRecipients(string? recipients) =>
        string.IsNullOrWhiteSpace(recipients)
            ? []
            : recipients.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static string NormalizeRecipients(string recipients) =>
        string.Join(", ", SplitRecipients(recipients));

    private static void Validate(
        string name,
        string dataset,
        ExportFormat format,
        ScheduleFrequency frequency,
        string recipients)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("reports.schedule.name", "A schedule name is required.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException("reports.schedule.name",
                $"The schedule name must be {MaxNameLength} characters or fewer.");
        if (DatasetCatalog.Normalize(dataset) is null)
            throw new DomainException("reports.schedule.dataset", "Select a valid report dataset.");
        if (!Enum.IsDefined(format))
            throw new DomainException("reports.schedule.format", "Select a valid export format.");
        if (!Enum.IsDefined(frequency))
            throw new DomainException("reports.schedule.frequency", "Select a valid schedule frequency.");

        if (string.IsNullOrWhiteSpace(recipients))
            throw new DomainException("reports.schedule.recipients", "Enter at least one recipient email address.");
        if (recipients.Trim().Length > MaxRecipientsLength)
            throw new DomainException("reports.schedule.recipients",
                $"Recipients must be {MaxRecipientsLength} characters or fewer.");

        var tokens = SplitRecipients(recipients);
        if (tokens.Length == 0)
            throw new DomainException("reports.schedule.recipients", "Enter at least one recipient email address.");
        if (tokens.Any(token => !IsEmail(token)))
            throw new DomainException("reports.schedule.recipients",
                "Enter one or more valid recipient email addresses separated by commas.");
    }

    private static bool IsEmail(string value)
    {
        if (value.Any(char.IsWhiteSpace)) return false;
        var at = value.IndexOf('@');
        return at > 0 && at == value.LastIndexOf('@') && at < value.Length - 1
            && value.IndexOf('.', at + 1) > at + 1
            && !value.EndsWith('.');
    }
}

/// <summary>
/// An immutable record of a schedule run. Every field is copied from the schedule at run time
/// so history stays accurate even if the schedule is renamed, retargeted or paused later.
/// </summary>
public sealed class ReportRun : AggregateRoot
{
    public const int MaxTriggeredByLength = 120;

    public Guid ScheduleId { get; private set; }
    public string ScheduleNumber { get; private set; } = string.Empty;
    public string ScheduleName { get; private set; } = string.Empty;
    public string Dataset { get; private set; } = string.Empty;
    public ExportFormat Format { get; private set; }
    public ScheduleFrequency Frequency { get; private set; }
    public string Recipients { get; private set; } = string.Empty;
    public int RowCount { get; private set; }
    public DateTimeOffset RunAt { get; private set; }
    public string? TriggeredBy { get; private set; }

    public static ReportRun Capture(
        ReportSchedule schedule,
        int rowCount,
        DateTimeOffset runAt,
        string? triggeredBy)
    {
        if (rowCount < 0)
            throw new DomainException("reports.run.row_count", "Row count cannot be negative.");

        var trigger = KpiDefinition.Clean(triggeredBy);
        if (trigger is { Length: > MaxTriggeredByLength })
            throw new DomainException("reports.run.triggered_by",
                $"The triggered by value must be {MaxTriggeredByLength} characters or fewer.");

        return new ReportRun
        {
            ScheduleId = schedule.Id,
            ScheduleNumber = schedule.Number,
            ScheduleName = schedule.Name,
            Dataset = schedule.Dataset,
            Format = schedule.Format,
            Frequency = schedule.Frequency,
            Recipients = schedule.Recipients,
            RowCount = rowCount,
            RunAt = runAt,
            TriggeredBy = trigger
        };
    }
}
