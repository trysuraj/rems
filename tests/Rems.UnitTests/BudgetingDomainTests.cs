using Rems.Modules.Budgeting.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class BudgetTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    private static Budget NewBudget(string name = "Corporate operating budget")
    {
        var budget = Budget.Create(" bud-2026-0001 ", name, 2026, BudgetScope.Company,
            " Head office ", " usd ", " Annual plan ");
        budget.AddLine(BudgetLine.Create("4000", "Sales revenue", BudgetLineType.Revenue,
            "Plot sales", 1_200_000m, null));
        return budget;
    }

    [Fact]
    public void Create_normalises_the_header_and_starts_as_draft()
    {
        var budget = Budget.Create(" bud-2026-0001 ", " Corporate operating budget ", 2026,
            BudgetScope.Company, " Head office ", " usd ", " Annual plan ");

        Assert.Equal("BUD-2026-0001", budget.Number);
        Assert.Equal("Corporate operating budget", budget.Name);
        Assert.Equal(2026, budget.FiscalYear);
        Assert.Equal(BudgetScope.Company, budget.Scope);
        Assert.Equal("Head office", budget.ScopeName);
        Assert.Equal("USD", budget.Currency);
        Assert.Equal(BudgetStatus.Draft, budget.Status);
        Assert.Equal("Annual plan", budget.Notes);
    }

    [Fact]
    public void Create_requires_a_name_and_a_plausible_year()
    {
        Assert.Equal("budget.name.required", Assert.Throws<DomainException>(() =>
            Budget.Create("BUD-1", " ", 2026, BudgetScope.Company, null, "USD", null)).Code);

        Assert.Equal("budget.year.invalid", Assert.Throws<DomainException>(() =>
            Budget.Create("BUD-1", "Plan", 1999, BudgetScope.Company, null, "USD", null)).Code);
    }

    [Fact]
    public void Update_is_only_allowed_while_draft()
    {
        var budget = NewBudget();
        budget.Update(" Revised plan ", 2027, BudgetScope.Department, " Finance ", " eur ", null);

        Assert.Equal("Revised plan", budget.Name);
        Assert.Equal(2027, budget.FiscalYear);
        Assert.Equal(BudgetScope.Department, budget.Scope);
        Assert.Equal("Finance", budget.ScopeName);
        Assert.Equal("EUR", budget.Currency);
        Assert.Null(budget.Notes);

        budget.Approve(Now);
        Assert.Equal("budget.locked", Assert.Throws<DomainException>(() =>
            budget.Update("Again", 2027, BudgetScope.Department, null, "EUR", null)).Code);
    }

    [Fact]
    public void Lines_reject_duplicate_accounts_and_non_positive_amounts()
    {
        var budget = NewBudget();

        Assert.Equal("budget.line.account.duplicate", Assert.Throws<DomainException>(() =>
            budget.AddLine(BudgetLine.Create("4000", "Sales revenue", BudgetLineType.Revenue,
                null, 10m, null))).Code);

        Assert.Equal("budget.line.amount", Assert.Throws<DomainException>(() =>
            BudgetLine.Create("4000", "Sales revenue", BudgetLineType.Revenue, null, 0m, null)).Code);
    }

    [Fact]
    public void Lines_cannot_be_changed_once_the_budget_leaves_draft()
    {
        var budget = NewBudget();
        budget.Approve(Now);

        Assert.Equal("budget.locked", Assert.Throws<DomainException>(() =>
            budget.AddLine(BudgetLine.Create("5000", "Cost of sales", BudgetLineType.Expense,
                null, 10m, null))).Code);
    }

    [Fact]
    public void Approve_requires_at_least_one_line()
    {
        var budget = Budget.Create("BUD-2026-0002", "Empty plan", 2026, BudgetScope.Company,
            null, "USD", null);

        Assert.Equal("budget.lines.required", Assert.Throws<DomainException>(() =>
            budget.Approve(Now)).Code);
    }

    [Fact]
    public void Lifecycle_moves_draft_to_approved_to_active_to_closed()
    {
        var budget = NewBudget();

        budget.Approve(Now);
        Assert.Equal(BudgetStatus.Approved, budget.Status);
        Assert.Equal(Now, budget.ApprovedAt);

        budget.Activate(Now.AddDays(1));
        Assert.Equal(BudgetStatus.Active, budget.Status);
        Assert.Equal(Now.AddDays(1), budget.ActivatedAt);

        budget.Close(Now.AddMonths(11));
        Assert.Equal(BudgetStatus.Closed, budget.Status);
        Assert.Equal(Now.AddMonths(11), budget.ClosedAt);
    }

    [Fact]
    public void Lifecycle_steps_require_the_previous_state()
    {
        var budget = NewBudget();

        Assert.Equal("budget.not_approved", Assert.Throws<DomainException>(() =>
            budget.Activate(Now)).Code);

        budget.Approve(Now);
        Assert.Equal("budget.not_draft", Assert.Throws<DomainException>(() =>
            budget.Approve(Now)).Code);
        Assert.Equal("budget.not_active", Assert.Throws<DomainException>(() =>
            budget.Close(Now)).Code);
    }

    [Fact]
    public void Cancel_is_allowed_before_closure_only()
    {
        var draft = NewBudget();
        draft.Cancel();
        Assert.Equal(BudgetStatus.Cancelled, draft.Status);

        var active = NewBudget();
        active.Approve(Now);
        active.Activate(Now);
        active.Cancel();
        Assert.Equal(BudgetStatus.Cancelled, active.Status);

        var closed = NewBudget();
        closed.Approve(Now);
        closed.Activate(Now);
        closed.Close(Now);
        Assert.Equal("budget.not_cancellable", Assert.Throws<DomainException>(() =>
            closed.Cancel()).Code);
    }

    [Fact]
    public void Line_create_normalises_the_account_and_rounds_the_amount()
    {
        var line = BudgetLine.Create(" 4000 ", " Sales revenue ", BudgetLineType.Revenue,
            " Plot sales ", 1_200_000.456m, " Annual ");

        Assert.Equal("4000", line.AccountCode);
        Assert.Equal("Sales revenue", line.AccountName);
        Assert.Equal(BudgetLineType.Revenue, line.LineType);
        Assert.Equal("Plot sales", line.Description);
        Assert.Equal(1_200_000.46m, line.PlannedAmount);
        Assert.Equal("Annual", line.Notes);
    }
}
