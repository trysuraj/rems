using Rems.Modules.Workspace.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class WorkspaceDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static readonly Guid ProjectId = Guid.NewGuid();

    private static WorkspaceProject NewProject(
        string number = "PRJ-2026-0001",
        string name = "Palm Grove Phase 2 Infrastructure",
        string site = "Palm Grove Estate, Dar es Salaam",
        string? manager = "Daniel Otieno",
        DateOnly? startDate = null,
        DateOnly? targetEndDate = null,
        decimal budget = 480_000_000m,
        string? description = "Roads, drainage and street lighting.",
        string? notes = "Weekly progress meeting every Monday.") =>
        WorkspaceProject.Create(number, name, site, manager,
            startDate ?? new DateOnly(2026, 8, 6),
            targetEndDate ?? new DateOnly(2027, 2, 28),
            budget, description, notes);

    private static ProjectTask NewTask(
        Guid? projectId = null,
        string number = "TSK-2026-0001",
        string title = "Set out phase two plot boundary pegs",
        string? description = "Survey and peg all phase two plots.",
        string? assignee = "John Mwita",
        TaskPriority priority = TaskPriority.High,
        DateOnly? dueDate = null) =>
        ProjectTask.Create(projectId ?? ProjectId, number, title, description, assignee,
            priority, dueDate ?? new DateOnly(2026, 12, 22));

    private static Snag NewSnag(
        Guid? projectId = null,
        string number = "SNG-2026-0001",
        string title = "Hairline crack in block A column",
        string? description = "A hairline crack was observed on column C4.",
        string location = "Block A, grid C4",
        string? raisedBy = "Baraka Mwita",
        string? assignee = "John Mwita",
        SnagSeverity severity = SnagSeverity.High,
        DateOnly? raisedDate = null,
        DateOnly? dueDate = null) =>
        Snag.Create(projectId ?? ProjectId, number, title, description, location,
            raisedBy, assignee, severity,
            raisedDate ?? new DateOnly(2026, 12, 10),
            dueDate ?? new DateOnly(2026, 12, 20));

    private static SiteDiary NewDiary(
        Guid? projectId = null,
        string number = "SD-2026-0001",
        DateOnly? entryDate = null,
        DiaryWeather weather = DiaryWeather.Sunny,
        int workforceCount = 34,
        string workDone = "Poured ring beam concrete for block A.",
        string? issues = null,
        string? author = "Baraka Mwita") =>
        SiteDiary.Create(projectId ?? ProjectId, number,
            entryDate ?? new DateOnly(2026, 12, 17), weather, workforceCount,
            workDone, issues, author);

    private static DomainException Fails(Action action) => Assert.Throws<DomainException>(action);

    // ----- projects --------------------------------------------------------

    [Fact]
    public void Project_create_normalises_fields_and_starts_planned()
    {
        var project = WorkspaceProject.Create(" prj-2026-0001 ", " Palm Grove Phase 2 ",
            " Palm Grove Estate ", " Daniel Otieno ",
            new DateOnly(2026, 8, 6), new DateOnly(2027, 2, 28),
            480_000_000m, " Roads and drainage. ", " Weekly meeting. ");

        Assert.Equal("PRJ-2026-0001", project.Number);
        Assert.Equal("Palm Grove Phase 2", project.Name);
        Assert.Equal("Palm Grove Estate", project.Site);
        Assert.Equal("Daniel Otieno", project.Manager);
        Assert.Equal(480_000_000m, project.Budget);
        Assert.Equal("Roads and drainage.", project.Description);
        Assert.Equal("Weekly meeting.", project.Notes);
        Assert.Equal(ProjectStatus.Planned, project.Status);
        Assert.NotEqual(Guid.Empty, project.Id);
    }

    [Fact]
    public void Project_create_validates_number_name_site_dates_budget_and_lengths()
    {
        Assert.Equal("workspace.project.number", Fails(() => NewProject(number: " ")).Code);
        Assert.Equal("workspace.project.number",
            Fails(() => NewProject(number: new string('x', 25))).Code);
        Assert.Equal("workspace.project.name", Fails(() => NewProject(name: " ")).Code);
        Assert.Equal("workspace.project.name",
            Fails(() => NewProject(name: new string('x', 141))).Code);
        Assert.Equal("workspace.project.site", Fails(() => NewProject(site: " ")).Code);
        Assert.Equal("workspace.project.site",
            Fails(() => NewProject(site: new string('x', 161))).Code);
        Assert.Equal("workspace.project.manager",
            Fails(() => NewProject(manager: new string('x', 121))).Code);
        Assert.Equal("workspace.project.dates",
            Fails(() => NewProject(startDate: new DateOnly(2026, 2, 1), targetEndDate: new DateOnly(2026, 1, 1))).Code);
        Assert.Equal("workspace.project.budget", Fails(() => NewProject(budget: -1)).Code);
        Assert.Equal("workspace.project.description",
            Fails(() => NewProject(description: new string('x', 601))).Code);
        Assert.Equal("workspace.project.notes",
            Fails(() => NewProject(notes: new string('x', 601))).Code);
    }

    [Fact]
    public void Project_lifecycle_activates_holds_resumes_and_completes()
    {
        var project = NewProject();

        project.Activate(Now);
        Assert.Equal(ProjectStatus.Active, project.Status);
        Assert.Equal(Now, project.StartedAt);

        project.Hold();
        Assert.Equal(ProjectStatus.OnHold, project.Status);

        project.Resume();
        Assert.Equal(ProjectStatus.Active, project.Status);

        project.Complete(Now.AddDays(5));
        Assert.Equal(ProjectStatus.Completed, project.Status);
        Assert.Equal(Now.AddDays(5), project.CompletedAt);

        Assert.Equal("workspace.project.cannot_activate",
            Fails(() => project.Activate(Now)).Code);
        Assert.Equal("workspace.project.cannot_cancel",
            Fails(() => project.Cancel(Now, "Too late")).Code);
    }

    [Fact]
    public void Project_can_be_cancelled_from_open_states_and_locks_afterwards()
    {
        var planned = NewProject();
        planned.Cancel(Now, " Scope deferred. ");
        Assert.Equal(ProjectStatus.Cancelled, planned.Status);
        Assert.Equal(Now, planned.CancelledAt);
        Assert.Equal("Scope deferred.", planned.CancelReason);

        var active = NewProject();
        active.Activate(Now);
        active.Cancel(Now, null);
        Assert.Equal("Cancelled by user.", active.CancelReason);

        var onHold = NewProject();
        onHold.Activate(Now);
        onHold.Hold();
        onHold.Cancel(Now, "No budget");
        Assert.Equal(ProjectStatus.Cancelled, onHold.Status);

        Assert.Equal("workspace.project.cannot_cancel",
            Fails(() => planned.Cancel(Now, "Again")).Code);
        Assert.Equal("workspace.project.locked",
            Fails(() => planned.Update("Name", "Site", null, new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 1), 10, null, null)).Code);
        Assert.Equal("workspace.project.cancel_reason",
            Fails(() => NewProject().Cancel(Now, new string('x', 301))).Code);
    }

    [Fact]
    public void Project_update_edits_open_projects_and_validates_fields()
    {
        var project = NewProject();

        project.Update(" Palm Grove Phase 2B ", " Palm Grove Estate ", " ",
            new DateOnly(2026, 9, 1), new DateOnly(2027, 3, 31), 520_000_000m,
            " Updated scope. ", null);

        Assert.Equal("Palm Grove Phase 2B", project.Name);
        Assert.Equal("Palm Grove Estate", project.Site);
        Assert.Null(project.Manager);
        Assert.Equal(new DateOnly(2026, 9, 1), project.StartDate);
        Assert.Equal(new DateOnly(2027, 3, 31), project.TargetEndDate);
        Assert.Equal(520_000_000m, project.Budget);
        Assert.Equal("Updated scope.", project.Description);
        Assert.Null(project.Notes);

        Assert.Equal("workspace.project.name",
            Fails(() => project.Update(" ", "Site", null, new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 1), 0, null, null)).Code);
        Assert.Equal("workspace.project.budget",
            Fails(() => project.Update("Name", "Site", null, new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 1), -5, null, null)).Code);
    }

    [Fact]
    public void Project_rejects_invalid_state_transitions()
    {
        var planned = NewProject();
        Assert.Equal("workspace.project.cannot_hold", Fails(() => planned.Hold()).Code);
        Assert.Equal("workspace.project.cannot_resume", Fails(() => planned.Resume()).Code);
        Assert.Equal("workspace.project.cannot_complete",
            Fails(() => planned.Complete(Now)).Code);

        var active = NewProject();
        active.Activate(Now);
        Assert.Equal("workspace.project.cannot_activate",
            Fails(() => active.Activate(Now)).Code);
        Assert.Equal("workspace.project.cannot_resume", Fails(() => active.Resume()).Code);

        var onHold = NewProject();
        onHold.Activate(Now);
        onHold.Hold();
        Assert.Equal("workspace.project.cannot_hold", Fails(() => onHold.Hold()).Code);
        Assert.Equal("workspace.project.cannot_complete",
            Fails(() => onHold.Complete(Now)).Code);
    }

    // ----- tasks -----------------------------------------------------------

    [Fact]
    public void Task_create_normalises_fields_and_starts_todo()
    {
        var task = ProjectTask.Create(ProjectId, " tsk-2026-0001 ", " Set out pegs ",
            " Survey pegs. ", " John Mwita ", TaskPriority.High, new DateOnly(2026, 12, 22));

        Assert.Equal(ProjectId, task.ProjectId);
        Assert.Equal("TSK-2026-0001", task.Number);
        Assert.Equal("Set out pegs", task.Title);
        Assert.Equal("Survey pegs.", task.Description);
        Assert.Equal("John Mwita", task.Assignee);
        Assert.Equal(TaskPriority.High, task.Priority);
        Assert.Equal(new DateOnly(2026, 12, 22), task.DueDate);
        Assert.Equal(WorkTaskStatus.Todo, task.Status);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void Task_create_validates_inputs()
    {
        Assert.Equal("workspace.task.project",
            Fails(() => NewTask(projectId: Guid.Empty)).Code);
        Assert.Equal("workspace.task.number", Fails(() => NewTask(number: " ")).Code);
        Assert.Equal("workspace.task.title", Fails(() => NewTask(title: " ")).Code);
        Assert.Equal("workspace.task.title",
            Fails(() => NewTask(title: new string('x', 161))).Code);
        Assert.Equal("workspace.task.assignee",
            Fails(() => NewTask(assignee: new string('x', 121))).Code);
        Assert.Equal("workspace.task.priority",
            Fails(() => NewTask(priority: (TaskPriority)99)).Code);
        Assert.Equal("workspace.task.due_date",
            Fails(() => ProjectTask.Create(ProjectId, "TSK-2026-0001", "Set out pegs",
                null, null, TaskPriority.Medium, default)).Code);
    }

    [Fact]
    public void Task_lifecycle_starts_blocks_unblocks_completes_and_reopens()
    {
        var task = NewTask();

        task.Start();
        Assert.Equal(WorkTaskStatus.InProgress, task.Status);

        task.Block(" Supplier delivery delayed. ");
        Assert.Equal(WorkTaskStatus.Blocked, task.Status);
        Assert.Equal("Supplier delivery delayed.", task.BlockedReason);

        task.Unblock();
        Assert.Equal(WorkTaskStatus.InProgress, task.Status);
        Assert.Null(task.BlockedReason);

        task.Complete(Now);
        Assert.Equal(WorkTaskStatus.Done, task.Status);
        Assert.Equal(Now, task.CompletedAt);

        task.Reopen();
        Assert.Equal(WorkTaskStatus.InProgress, task.Status);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void Task_rejects_invalid_transitions_and_locks_done_edits()
    {
        var task = NewTask();
        Assert.Equal("workspace.task.cannot_block", Fails(() => task.Block("No")).Code);
        Assert.Equal("workspace.task.cannot_complete", Fails(() => task.Complete(Now)).Code);
        Assert.Equal("workspace.task.not_blocked", Fails(() => task.Unblock()).Code);
        Assert.Equal("workspace.task.not_done", Fails(() => task.Reopen()).Code);

        task.Start();
        Assert.Equal("workspace.task.cannot_start", Fails(() => task.Start()).Code);
        Assert.Equal("workspace.task.blocked_reason", Fails(() => task.Block(" ")).Code);
        Assert.Equal("workspace.task.blocked_reason",
            Fails(() => task.Block(new string('x', 301))).Code);

        task.Complete(Now);
        Assert.Equal("workspace.task.locked",
            Fails(() => task.Update(ProjectId, "New title", null, null,
                TaskPriority.Low, new DateOnly(2026, 12, 30))).Code);
        Assert.Equal("workspace.task.cannot_start", Fails(() => task.Start()).Code);
    }

    [Fact]
    public void Task_update_changes_open_task_fields()
    {
        var task = NewTask();
        task.Start();

        task.Update(Guid.NewGuid(), " Inspect ring beam ", " Check cover. ", " Neema Msuya ",
            TaskPriority.Critical, new DateOnly(2027, 1, 5));

        Assert.NotEqual(ProjectId, task.ProjectId);
        Assert.Equal("Inspect ring beam", task.Title);
        Assert.Equal("Check cover.", task.Description);
        Assert.Equal("Neema Msuya", task.Assignee);
        Assert.Equal(TaskPriority.Critical, task.Priority);
        Assert.Equal(new DateOnly(2027, 1, 5), task.DueDate);
        Assert.Equal(WorkTaskStatus.InProgress, task.Status);
    }

    // ----- snags -----------------------------------------------------------

    [Fact]
    public void Snag_create_normalises_fields_and_starts_open()
    {
        var snag = Snag.Create(ProjectId, " sng-2026-0001 ", " Hairline crack ",
            " Observed on column C4. ", " Block A, grid C4 ", " Baraka Mwita ",
            " John Mwita ", SnagSeverity.High, new DateOnly(2026, 12, 10),
            new DateOnly(2026, 12, 20));

        Assert.Equal("SNG-2026-0001", snag.Number);
        Assert.Equal("Hairline crack", snag.Title);
        Assert.Equal("Observed on column C4.", snag.Description);
        Assert.Equal("Block A, grid C4", snag.Location);
        Assert.Equal("Baraka Mwita", snag.RaisedBy);
        Assert.Equal("John Mwita", snag.Assignee);
        Assert.Equal(SnagSeverity.High, snag.Severity);
        Assert.Equal(SnagStatus.Open, snag.Status);
    }

    [Fact]
    public void Snag_create_validates_inputs()
    {
        Assert.Equal("workspace.snag.project",
            Fails(() => NewSnag(projectId: Guid.Empty)).Code);
        Assert.Equal("workspace.snag.title", Fails(() => NewSnag(title: " ")).Code);
        Assert.Equal("workspace.snag.location", Fails(() => NewSnag(location: " ")).Code);
        Assert.Equal("workspace.snag.severity",
            Fails(() => NewSnag(severity: (SnagSeverity)99)).Code);
        Assert.Equal("workspace.snag.dates",
            Fails(() => NewSnag(raisedDate: new DateOnly(2026, 12, 20),
                dueDate: new DateOnly(2026, 12, 10))).Code);
        Assert.Equal("workspace.snag.raised_by",
            Fails(() => NewSnag(raisedBy: new string('x', 121))).Code);
        Assert.Equal("workspace.snag.assignee",
            Fails(() => NewSnag(assignee: new string('x', 121))).Code);
    }

    [Fact]
    public void Snag_lifecycle_starts_resolves_closes_and_reopens()
    {
        var snag = NewSnag();

        snag.Start();
        Assert.Equal(SnagStatus.InProgress, snag.Status);

        snag.Resolve(Now, " Seal replaced and tested. ");
        Assert.Equal(SnagStatus.Resolved, snag.Status);
        Assert.Equal(Now, snag.ResolvedAt);
        Assert.Equal("Seal replaced and tested.", snag.ResolutionNotes);

        snag.Close(Now.AddDays(2));
        Assert.Equal(SnagStatus.Closed, snag.Status);
        Assert.Equal(Now.AddDays(2), snag.ClosedAt);

        snag.Reopen();
        Assert.Equal(SnagStatus.Open, snag.Status);
        Assert.Null(snag.ResolvedAt);
        Assert.Null(snag.ClosedAt);
        Assert.Null(snag.ResolutionNotes);
    }

    [Fact]
    public void Snag_rejects_invalid_transitions_notes_and_locked_edits()
    {
        var snag = NewSnag();
        Assert.Equal("workspace.snag.cannot_resolve", Fails(() => snag.Resolve(Now, "Done")).Code);
        Assert.Equal("workspace.snag.cannot_close", Fails(() => snag.Close(Now)).Code);
        Assert.Equal("workspace.snag.cannot_reopen", Fails(() => snag.Reopen()).Code);

        snag.Start();
        Assert.Equal("workspace.snag.cannot_start", Fails(() => snag.Start()).Code);
        Assert.Equal("workspace.snag.resolution_notes", Fails(() => snag.Resolve(Now, " ")).Code);

        snag.Resolve(Now, "Seal replaced.");
        Assert.Equal("workspace.snag.cannot_resolve", Fails(() => snag.Resolve(Now, "Again")).Code);
        Assert.Equal("workspace.snag.locked",
            Fails(() => snag.Update(ProjectId, "New", null, "Loc", null, null,
                SnagSeverity.Low, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2))).Code);

        snag.Close(Now);
        Assert.Equal("workspace.snag.cannot_close", Fails(() => snag.Close(Now)).Code);
        Assert.Equal("workspace.snag.locked",
            Fails(() => snag.Update(ProjectId, "New", null, "Loc", null, null,
                SnagSeverity.Low, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2))).Code);
    }

    [Fact]
    public void Snag_update_changes_open_snag_fields()
    {
        var snag = NewSnag();
        snag.Start();

        snag.Update(ProjectId, " Crack sealed ", " Seal replaced. ", " Block A ", " Daniel Otieno ",
            " Neema Msuya ", SnagSeverity.Medium, new DateOnly(2026, 12, 11),
            new DateOnly(2026, 12, 24));

        Assert.Equal("Crack sealed", snag.Title);
        Assert.Equal("Seal replaced.", snag.Description);
        Assert.Equal("Block A", snag.Location);
        Assert.Equal("Daniel Otieno", snag.RaisedBy);
        Assert.Equal("Neema Msuya", snag.Assignee);
        Assert.Equal(SnagSeverity.Medium, snag.Severity);
        Assert.Equal(new DateOnly(2026, 12, 11), snag.RaisedDate);
        Assert.Equal(new DateOnly(2026, 12, 24), snag.DueDate);
    }

    // ----- site diaries ----------------------------------------------------

    [Fact]
    public void Diary_create_normalises_fields_and_updates()
    {
        var diary = SiteDiary.Create(ProjectId, " sd-2026-0001 ", new DateOnly(2026, 12, 17),
            DiaryWeather.Cloudy, 28, " Poured ring beam concrete. ", " Pump arrived late. ",
            " Baraka Mwita ");

        Assert.Equal("SD-2026-0001", diary.Number);
        Assert.Equal(new DateOnly(2026, 12, 17), diary.EntryDate);
        Assert.Equal(DiaryWeather.Cloudy, diary.Weather);
        Assert.Equal(28, diary.WorkforceCount);
        Assert.Equal("Poured ring beam concrete.", diary.WorkDone);
        Assert.Equal("Pump arrived late.", diary.Issues);
        Assert.Equal("Baraka Mwita", diary.Author);

        diary.Update(Guid.NewGuid(), new DateOnly(2026, 12, 18), DiaryWeather.Rainy, 12,
            " Covered cement bags. ", " ", " John Mwita ");

        Assert.Equal("Covered cement bags.", diary.WorkDone);
        Assert.Null(diary.Issues);
        Assert.Equal(DiaryWeather.Rainy, diary.Weather);
        Assert.Equal(12, diary.WorkforceCount);
    }

    [Fact]
    public void Diary_validates_inputs()
    {
        Assert.Equal("workspace.diary.project",
            Fails(() => NewDiary(projectId: Guid.Empty)).Code);
        Assert.Equal("workspace.diary.number", Fails(() => NewDiary(number: " ")).Code);
        Assert.Equal("workspace.diary.date",
            Fails(() => SiteDiary.Create(ProjectId, "SD-2026-0001", default,
                DiaryWeather.Sunny, 1, "Work done.", null, null)).Code);
        Assert.Equal("workspace.diary.workforce", Fails(() => NewDiary(workforceCount: -1)).Code);
        Assert.Equal("workspace.diary.work_done", Fails(() => NewDiary(workDone: " ")).Code);
        Assert.Equal("workspace.diary.work_done",
            Fails(() => NewDiary(workDone: new string('x', 1001))).Code);
        Assert.Equal("workspace.diary.issues",
            Fails(() => NewDiary(issues: new string('x', 601))).Code);
        Assert.Equal("workspace.diary.author",
            Fails(() => NewDiary(author: new string('x', 121))).Code);
        Assert.Equal("workspace.diary.weather",
            Fails(() => NewDiary(weather: (DiaryWeather)99)).Code);
    }
}
