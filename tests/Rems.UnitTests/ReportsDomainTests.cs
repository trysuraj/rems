using Rems.Modules.Reports.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class ReportsDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static KpiDefinition NewKpi(
        string number = "KPI-2026-0001",
        string name = "Contracted sales value",
        string category = "Sales",
        string? description = "Value of active sale contracts.",
        string metric = "sales.contract_value",
        TargetDirection direction = TargetDirection.HigherIsBetter,
        decimal? target = 300000m) =>
        KpiDefinition.Create(number, name, category, description, metric, direction, target);

    private static SavedReportView NewView(
        string number = "RPT-2026-0001",
        string name = "Sales contracts",
        string? description = "All active sale contracts.",
        string dataset = "sales-contracts",
        string owner = "Rehama Mwangi",
        bool isShared = true) =>
        SavedReportView.Create(number, name, description, dataset, owner, isShared);

    private static ReportSchedule NewSchedule(
        string number = "EXP-2026-0001",
        string name = "Daily SLA breach digest",
        string dataset = "helpdesk-sla",
        ExportFormat format = ExportFormat.Csv,
        ScheduleFrequency frequency = ScheduleFrequency.Daily,
        string recipients = "neema.kessy@rems.local, daniel.otieno@rems.local",
        DateTimeOffset? now = null) =>
        ReportSchedule.Create(number, name, dataset, format, frequency, recipients, now ?? Now);

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    // ----- KPI definitions -------------------------------------------------

    [Fact]
    public void Kpi_create_normalises_fields_and_starts_active()
    {
        var kpi = NewKpi(
            number: " kpi-2026-0001 ",
            name: " Contracted sales value ",
            category: " sales ",
            description: " Value of active sale contracts. ",
            metric: " SALES.CONTRACT_VALUE ",
            direction: TargetDirection.LowerIsBetter,
            target: 125000.50m);

        Assert.Equal("KPI-2026-0001", kpi.Number);
        Assert.Equal("Contracted sales value", kpi.Name);
        Assert.Equal("Sales", kpi.Category);
        Assert.Equal("Value of active sale contracts.", kpi.Description);
        Assert.Equal("sales.contract_value", kpi.Metric);
        Assert.Equal(TargetDirection.LowerIsBetter, kpi.Direction);
        Assert.Equal(125000.50m, kpi.TargetValue);
        Assert.Equal(KpiStatus.Active, kpi.Status);
        Assert.Null(kpi.ArchivedAt);
        Assert.NotEqual(Guid.Empty, kpi.Id);
    }

    [Fact]
    public void Kpi_create_validates_inputs()
    {
        Assert.Equal("reports.kpi.number", Fails(() => NewKpi(number: " ")).Code);
        Assert.Equal("reports.kpi.number",
            Fails(() => NewKpi(number: new string('x', 25))).Code);
        Assert.Equal("reports.kpi.name", Fails(() => NewKpi(name: " ")).Code);
        Assert.Equal("reports.kpi.name",
            Fails(() => NewKpi(name: new string('x', 121))).Code);
        Assert.Equal("reports.kpi.category", Fails(() => NewKpi(category: " ")).Code);
        Assert.Equal("reports.kpi.category", Fails(() => NewKpi(category: "Legal")).Code);
        Assert.Equal("reports.kpi.description",
            Fails(() => NewKpi(description: new string('x', 401))).Code);
        Assert.Equal("reports.kpi.metric", Fails(() => NewKpi(metric: " ")).Code);
        Assert.Equal("reports.kpi.metric", Fails(() => NewKpi(metric: "sales.unknown")).Code);
        Assert.Equal("reports.kpi.direction",
            Fails(() => NewKpi(direction: (TargetDirection)99)).Code);
        Assert.Equal("reports.kpi.target", Fails(() => NewKpi(target: -1m)).Code);
    }

    [Fact]
    public void Kpi_update_changes_definition_and_blocks_archived_rows()
    {
        var kpi = NewKpi();

        kpi.Update("Open tickets", "Customer", "Tickets still open.",
            "helpdesk.open_tickets", TargetDirection.LowerIsBetter, 5m);

        Assert.Equal("Open tickets", kpi.Name);
        Assert.Equal("Customer", kpi.Category);
        Assert.Equal("Tickets still open.", kpi.Description);
        Assert.Equal("helpdesk.open_tickets", kpi.Metric);
        Assert.Equal(TargetDirection.LowerIsBetter, kpi.Direction);
        Assert.Equal(5m, kpi.TargetValue);

        kpi.Archive(Now);
        Assert.Equal("reports.kpi.locked",
            Fails(() => kpi.Update("Blocked", "Sales", null,
                "sales.contract_value", TargetDirection.HigherIsBetter, 1m)).Code);
    }

    [Fact]
    public void Kpi_archive_and_reactivate_follow_the_lifecycle()
    {
        var kpi = NewKpi();

        kpi.Archive(Now);
        Assert.Equal(KpiStatus.Archived, kpi.Status);
        Assert.Equal(Now, kpi.ArchivedAt);
        Assert.Equal("reports.kpi.cannot_archive",
            Fails(() => kpi.Archive(Now.AddDays(1))).Code);

        kpi.Reactivate();
        Assert.Equal(KpiStatus.Active, kpi.Status);
        Assert.Null(kpi.ArchivedAt);
        Assert.Equal("reports.kpi.cannot_reactivate", Fails(() => kpi.Reactivate()).Code);
    }

    [Theory]
    [InlineData(TargetDirection.HigherIsBetter, 300000, 322122, "On track")]
    [InlineData(TargetDirection.HigherIsBetter, 300000, 250000, "Off track")]
    [InlineData(TargetDirection.LowerIsBetter, 250000, 237677, "On track")]
    [InlineData(TargetDirection.LowerIsBetter, 250000, 260000, "Off track")]
    public void Kpi_health_respects_direction(
        TargetDirection direction, decimal target, decimal current, string expected)
    {
        var kpi = NewKpi(direction: direction, target: target);
        Assert.Equal(expected, kpi.Health(current));
    }

    [Fact]
    public void Kpi_health_reports_no_target_without_target_or_current_value()
    {
        Assert.Equal("No target", NewKpi(target: null).Health(100m));
        Assert.Equal("No target", NewKpi().Health(null));
    }

    [Fact]
    public void Kpi_categories_normalise_known_values_only()
    {
        Assert.Equal("Customer", KpiCategories.Normalize(" customer "));
        Assert.Null(KpiCategories.Normalize("Legal"));
        Assert.Null(KpiCategories.Normalize(" "));
        Assert.Equal(6, KpiCategories.All.Count);
    }

    // ----- saved views -----------------------------------------------------

    [Fact]
    public void View_create_normalises_fields_and_starts_active()
    {
        var view = NewView(
            number: " rpt-2026-0001 ",
            name: " Sales contracts ",
            description: " All active sale contracts. ",
            dataset: " SALES-CONTRACTS ",
            owner: " Rehama Mwangi ");

        Assert.Equal("RPT-2026-0001", view.Number);
        Assert.Equal("Sales contracts", view.Name);
        Assert.Equal("All active sale contracts.", view.Description);
        Assert.Equal("sales-contracts", view.Dataset);
        Assert.Equal("Rehama Mwangi", view.Owner);
        Assert.True(view.IsShared);
        Assert.Equal(SavedViewStatus.Active, view.Status);
        Assert.Null(view.ArchivedAt);
    }

    [Fact]
    public void View_create_validates_inputs()
    {
        Assert.Equal("reports.view.number", Fails(() => NewView(number: " ")).Code);
        Assert.Equal("reports.view.number",
            Fails(() => NewView(number: new string('x', 25))).Code);
        Assert.Equal("reports.view.name", Fails(() => NewView(name: " ")).Code);
        Assert.Equal("reports.view.name",
            Fails(() => NewView(name: new string('x', 121))).Code);
        Assert.Equal("reports.view.description",
            Fails(() => NewView(description: new string('x', 401))).Code);
        Assert.Equal("reports.view.dataset", Fails(() => NewView(dataset: " ")).Code);
        Assert.Equal("reports.view.dataset", Fails(() => NewView(dataset: "unknown-dataset")).Code);
        Assert.Equal("reports.view.owner", Fails(() => NewView(owner: " ")).Code);
        Assert.Equal("reports.view.owner",
            Fails(() => NewView(owner: new string('x', 121))).Code);
    }

    [Fact]
    public void View_update_changes_definition_and_blocks_archived_rows()
    {
        var view = NewView();

        view.Update("Collections ageing watchlist", "Overdue balances first.",
            "collections-ageing", "Grace Kimaro", false);

        Assert.Equal("Collections ageing watchlist", view.Name);
        Assert.Equal("collections-ageing", view.Dataset);
        Assert.Equal("Grace Kimaro", view.Owner);
        Assert.False(view.IsShared);

        view.Archive(Now);
        Assert.Equal("reports.view.locked",
            Fails(() => view.Update("Blocked", null, "sales-contracts", "Owner", true)).Code);
    }

    [Fact]
    public void View_archive_and_restore_follow_the_lifecycle()
    {
        var view = NewView();

        view.Archive(Now);
        Assert.Equal(SavedViewStatus.Archived, view.Status);
        Assert.Equal(Now, view.ArchivedAt);
        Assert.Equal("reports.view.cannot_archive",
            Fails(() => view.Archive(Now.AddDays(1))).Code);

        view.Restore();
        Assert.Equal(SavedViewStatus.Active, view.Status);
        Assert.Null(view.ArchivedAt);
        Assert.Equal("reports.view.cannot_restore", Fails(() => view.Restore()).Code);
    }

    // ----- schedules -------------------------------------------------------

    [Fact]
    public void Schedule_create_normalises_recipients_and_sets_next_run()
    {
        var schedule = NewSchedule(
            number: " exp-2026-0001 ",
            name: " Daily SLA breach digest ",
            dataset: " HELPDESK-SLA ",
            recipients: "neema.kessy@rems.local; daniel.otieno@rems.local, neema.kessy@rems.local");

        Assert.Equal("EXP-2026-0001", schedule.Number);
        Assert.Equal("Daily SLA breach digest", schedule.Name);
        Assert.Equal("helpdesk-sla", schedule.Dataset);
        Assert.Equal("neema.kessy@rems.local, daniel.otieno@rems.local, neema.kessy@rems.local",
            schedule.Recipients);
        Assert.Equal(ExportFormat.Csv, schedule.Format);
        Assert.Equal(ScheduleFrequency.Daily, schedule.Frequency);
        Assert.Equal(ScheduleStatus.Active, schedule.Status);
        Assert.Equal(Now.AddDays(1), schedule.NextRunAt);
        Assert.Null(schedule.LastRunAt);
    }

    [Fact]
    public void Schedule_create_validates_inputs()
    {
        Assert.Equal("reports.schedule.number", Fails(() => NewSchedule(number: " ")).Code);
        Assert.Equal("reports.schedule.number",
            Fails(() => NewSchedule(number: new string('x', 25))).Code);
        Assert.Equal("reports.schedule.name", Fails(() => NewSchedule(name: " ")).Code);
        Assert.Equal("reports.schedule.name",
            Fails(() => NewSchedule(name: new string('x', 121))).Code);
        Assert.Equal("reports.schedule.dataset", Fails(() => NewSchedule(dataset: " ")).Code);
        Assert.Equal("reports.schedule.dataset",
            Fails(() => NewSchedule(dataset: "unknown-dataset")).Code);
        Assert.Equal("reports.schedule.format",
            Fails(() => NewSchedule(format: (ExportFormat)99)).Code);
        Assert.Equal("reports.schedule.frequency",
            Fails(() => NewSchedule(frequency: (ScheduleFrequency)99)).Code);
        Assert.Equal("reports.schedule.recipients", Fails(() => NewSchedule(recipients: " ")).Code);
        Assert.Equal("reports.schedule.recipients",
            Fails(() => NewSchedule(recipients: new string('x', 401))).Code);
        Assert.Equal("reports.schedule.recipients",
            Fails(() => NewSchedule(recipients: "not-an-email")).Code);
        Assert.Equal("reports.schedule.recipients",
            Fails(() => NewSchedule(recipients: "neema@")).Code);
        Assert.Equal("reports.schedule.recipients",
            Fails(() => NewSchedule(recipients: "neema.kessy@rems.local, broken")).Code);
    }

    [Fact]
    public void Schedule_next_occurrence_matches_frequency()
    {
        Assert.Equal(Now.AddDays(1), ReportSchedule.NextOccurrence(ScheduleFrequency.Daily, Now));
        Assert.Equal(Now.AddDays(7), ReportSchedule.NextOccurrence(ScheduleFrequency.Weekly, Now));
        Assert.Equal(Now.AddMonths(1), ReportSchedule.NextOccurrence(ScheduleFrequency.Monthly, Now));
    }

    [Fact]
    public void Schedule_update_recomputes_next_run_only_when_frequency_changes()
    {
        var schedule = NewSchedule();
        var firstNextRun = schedule.NextRunAt;

        schedule.Update("Daily SLA breach digest", "helpdesk-sla", ExportFormat.Csv,
            ScheduleFrequency.Daily, "neema.kessy@rems.local", Now.AddDays(2));
        Assert.Equal(firstNextRun, schedule.NextRunAt);

        schedule.Update("Weekly SLA breach digest", "helpdesk-sla", ExportFormat.Excel,
            ScheduleFrequency.Weekly, "neema.kessy@rems.local", Now.AddDays(2));
        Assert.Equal(ScheduleFrequency.Weekly, schedule.Frequency);
        Assert.Equal(ExportFormat.Excel, schedule.Format);
        Assert.Equal(Now.AddDays(2).AddDays(7), schedule.NextRunAt);
    }

    [Fact]
    public void Schedule_update_does_not_recompute_next_run_while_paused()
    {
        var schedule = NewSchedule();
        schedule.Pause();

        schedule.Update("Weekly SLA breach digest", "helpdesk-sla", ExportFormat.Excel,
            ScheduleFrequency.Weekly, "neema.kessy@rems.local", Now.AddDays(2));

        Assert.Equal(ScheduleStatus.Paused, schedule.Status);
        Assert.Null(schedule.NextRunAt);
    }

    [Fact]
    public void Schedule_pause_and_resume_follow_the_lifecycle()
    {
        var schedule = NewSchedule();

        schedule.Pause();
        Assert.Equal(ScheduleStatus.Paused, schedule.Status);
        Assert.Null(schedule.NextRunAt);
        Assert.Equal("reports.schedule.cannot_pause", Fails(() => schedule.Pause()).Code);

        schedule.Resume(Now.AddDays(2));
        Assert.Equal(ScheduleStatus.Active, schedule.Status);
        Assert.Equal(Now.AddDays(2).AddDays(1), schedule.NextRunAt);
        Assert.Equal("reports.schedule.cannot_resume",
            Fails(() => schedule.Resume(Now.AddDays(3))).Code);
    }

    [Fact]
    public void Schedule_mark_run_records_last_run_and_fills_a_missing_next_run()
    {
        var schedule = NewSchedule();
        var next = schedule.NextRunAt;
        var runAt = Now.AddHours(1);

        schedule.MarkRun(runAt);
        Assert.Equal(runAt, schedule.LastRunAt);
        Assert.Equal(next, schedule.NextRunAt);

        schedule.NextRunAt = null;
        schedule.MarkRun(runAt.AddHours(1));
        Assert.Equal(runAt.AddHours(1), schedule.LastRunAt);
        Assert.Equal(runAt.AddHours(1).AddDays(1), schedule.NextRunAt);

        var paused = NewSchedule();
        paused.Pause();
        paused.MarkRun(runAt);
        Assert.Equal(runAt, paused.LastRunAt);
        Assert.Null(paused.NextRunAt);
    }

    [Fact]
    public void Schedule_split_recipients_handles_commas_and_semicolons()
    {
        var recipients = ReportSchedule.SplitRecipients(
            " a@rems.local; b@rems.local, , c@rems.local ");

        Assert.Equal(["a@rems.local", "b@rems.local", "c@rems.local"], recipients);
        Assert.Empty(ReportSchedule.SplitRecipients(" "));
    }

    // ----- run history -----------------------------------------------------

    [Fact]
    public void Run_capture_takes_an_immutable_snapshot_of_the_schedule()
    {
        var schedule = NewSchedule();
        var run = ReportRun.Capture(schedule, 12, Now.AddHours(1), " Neema Kessy ");

        Assert.Equal(schedule.Id, run.ScheduleId);
        Assert.Equal("EXP-2026-0001", run.ScheduleNumber);
        Assert.Equal("Daily SLA breach digest", run.ScheduleName);
        Assert.Equal("helpdesk-sla", run.Dataset);
        Assert.Equal(ExportFormat.Csv, run.Format);
        Assert.Equal(ScheduleFrequency.Daily, run.Frequency);
        Assert.Equal(schedule.Recipients, run.Recipients);
        Assert.Equal(12, run.RowCount);
        Assert.Equal(Now.AddHours(1), run.RunAt);
        Assert.Equal("Neema Kessy", run.TriggeredBy);

        schedule.Update("Renamed digest", "sales-contracts", ExportFormat.Excel,
            ScheduleFrequency.Monthly, "other@rems.local", Now.AddDays(1));

        Assert.Equal("Daily SLA breach digest", run.ScheduleName);
        Assert.Equal("helpdesk-sla", run.Dataset);
        Assert.Equal(ExportFormat.Csv, run.Format);
        Assert.Equal(ScheduleFrequency.Daily, run.Frequency);
    }

    [Fact]
    public void Run_capture_validates_row_count_and_trigger()
    {
        var schedule = NewSchedule();

        Assert.Equal("reports.run.row_count",
            Fails(() => ReportRun.Capture(schedule, -1, Now, null)).Code);
        Assert.Equal("reports.run.triggered_by",
            Fails(() => ReportRun.Capture(schedule, 1, Now, new string('x', 121))).Code);

        var run = ReportRun.Capture(schedule, 0, Now, " ");
        Assert.Null(run.TriggeredBy);
    }

    // ----- catalogues ------------------------------------------------------

    [Fact]
    public void Metric_catalogue_is_unique_and_normalises_codes()
    {
        Assert.Equal(16, MetricCatalog.All.Count);
        Assert.Equal(MetricCatalog.All.Count,
            MetricCatalog.All.Select(m => m.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(MetricCatalog.All, metric =>
        {
            Assert.False(string.IsNullOrWhiteSpace(metric.Name));
            Assert.False(string.IsNullOrWhiteSpace(metric.Unit));
            Assert.False(string.IsNullOrWhiteSpace(metric.Source));
        });

        Assert.Equal("sales.contract_value", MetricCatalog.Normalize(" SALES.CONTRACT_VALUE "));
        Assert.Null(MetricCatalog.Normalize("sales.unknown"));
        Assert.NotNull(MetricCatalog.Find("helpdesk.csat_average"));
    }

    [Fact]
    public void Dataset_catalogue_is_unique_and_columns_are_unique()
    {
        Assert.Equal(6, DatasetCatalog.All.Count);
        Assert.Equal(DatasetCatalog.All.Count,
            DatasetCatalog.All.Select(d => d.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(DatasetCatalog.All, dataset =>
        {
            Assert.False(string.IsNullOrWhiteSpace(dataset.Name));
            Assert.False(string.IsNullOrWhiteSpace(dataset.Source));
            Assert.InRange(dataset.Columns.Count, 1, 8);
            Assert.Equal(dataset.Columns.Count,
                dataset.Columns.Select(c => c.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        });

        Assert.Equal("sales-contracts", DatasetCatalog.Normalize(" SALES-CONTRACTS "));
        Assert.Null(DatasetCatalog.Normalize("unknown-dataset"));
        Assert.NotNull(DatasetCatalog.Find("asset-register"));
    }
}
