using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Shared;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class HrTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid FinanceId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static Employee NewEmployee(
        string number = " emp-0001 ",
        decimal baseSalary = 4_000m,
        decimal housing = 800m,
        decimal transport = 300m,
        int leaveDays = 24,
        DateOnly? hired = null) =>
        Employee.Create(number, " Sarah ", " Mwakalinga ", " Sarah.Mwakalinga@REMS.local ",
            " +255 754 110 221 ", " Finance Manager ", FinanceId,
            EmploymentType.Permanent, hired ?? new DateOnly(2019, 3, 4),
            baseSalary, housing, transport, " usd ", leaveDays, " Signs off payroll ");

    private static Employee SuspendedEmployee()
    {
        var employee = NewEmployee();
        employee.Suspend();
        return employee;
    }

    // ----- department ----------------------------------------------------

    [Fact]
    public void Department_create_normalises_code_and_name()
    {
        var department = Department.Create(" fin ", " Finance ", " Accounting and payroll ");

        Assert.Equal("FIN", department.Code);
        Assert.Equal("Finance", department.Name);
        Assert.Equal("Accounting and payroll", department.Description);
        Assert.True(department.IsActive);
    }

    [Fact]
    public void Department_requires_code_and_name()
    {
        Assert.Equal("hr.department.code", Assert.Throws<DomainException>(() =>
            Department.Create(" ", "Finance", null)).Code);
        Assert.Equal("hr.department.name", Assert.Throws<DomainException>(() =>
            Department.Create("FIN", " ", null)).Code);
    }

    [Fact]
    public void Department_update_records_name_description_and_active_flag()
    {
        var department = Department.Create("FIN", "Finance", null);
        department.Update(" Finance and Treasury ", " ", false);

        Assert.Equal("Finance and Treasury", department.Name);
        Assert.Null(department.Description);
        Assert.False(department.IsActive);
    }

    // ----- employee ------------------------------------------------------

    [Fact]
    public void Employee_create_normalises_the_profile_and_starts_active()
    {
        var employee = NewEmployee();

        Assert.Equal("EMP-0001", employee.Number);
        Assert.Equal("Sarah", employee.FirstName);
        Assert.Equal("Mwakalinga", employee.LastName);
        Assert.Equal("Sarah Mwakalinga", employee.FullName);
        Assert.Equal("sarah.mwakalinga@rems.local", employee.Email);
        Assert.Equal("+255 754 110 221", employee.Phone);
        Assert.Equal("Finance Manager", employee.JobTitle);
        Assert.Equal("USD", employee.Currency);
        Assert.Equal(EmployeeStatus.Active, employee.Status);
        Assert.Equal("Signs off payroll", employee.Notes);
        Assert.Equal(5_100m, HrMath.MonthlyGross(employee));
    }

    [Fact]
    public void Employee_create_rejects_invalid_economics_and_identity()
    {
        Assert.Equal("hr.employee.first_name", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", " ", "Mushi", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.last_name", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.job_title", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, " ", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.department", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, "Accountant", Guid.Empty,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.hire_date", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, default, 1_000m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.salary", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 0m, 0m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.allowance", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, -1m, 0m, "USD", 21, null)).Code);
        Assert.Equal("hr.employee.leave_days", Assert.Throws<DomainException>(() =>
            Employee.Create("EMP-1", "Peter", "Mushi", null, null, "Accountant", FinanceId,
                EmploymentType.Permanent, new DateOnly(2024, 1, 1), 1_000m, 0m, 0m, "USD", 61, null)).Code);
    }

    [Fact]
    public void Employee_update_rounds_salary_and_clears_optional_fields()
    {
        var employee = NewEmployee();
        employee.Update("Sarah", "Mwakalinga", " ", " ", "Finance Director",
            FinanceId, EmploymentType.Contract, new DateOnly(2020, 1, 6),
            5_000.126m, 900.005m, 350.004m, "eur", 28, " ");

        Assert.Null(employee.Email);
        Assert.Null(employee.Phone);
        Assert.Null(employee.Notes);
        Assert.Equal("Finance Director", employee.JobTitle);
        Assert.Equal(EmploymentType.Contract, employee.EmploymentType);
        Assert.Equal("EUR", employee.Currency);
        Assert.Equal(5_000.13m, employee.BaseSalary);
        Assert.Equal(900.01m, employee.HousingAllowance);
        Assert.Equal(350m, employee.TransportAllowance);
        Assert.Equal(28, employee.AnnualLeaveDays);
    }

    [Fact]
    public void Employee_lifecycle_suspends_and_resumes()
    {
        var employee = NewEmployee();
        employee.Suspend();
        Assert.Equal(EmployeeStatus.Suspended, employee.Status);
        Assert.Equal("hr.employee.suspended", Assert.Throws<DomainException>(employee.Suspend).Code);

        employee.Resume();
        Assert.Equal(EmployeeStatus.Active, employee.Status);
        Assert.Equal("hr.employee.active", Assert.Throws<DomainException>(employee.Resume).Code);
    }

    [Fact]
    public void Exit_records_evidence_and_closes_the_record()
    {
        var employee = NewEmployee();
        employee.Exit(new DateOnly(2026, 11, 30), " End of fixed-term contract. ");

        Assert.Equal(EmployeeStatus.Exited, employee.Status);
        Assert.Equal(new DateOnly(2026, 11, 30), employee.ExitDate);
        Assert.Equal("End of fixed-term contract.", employee.ExitReason);
        Assert.Equal("hr.employee.already_exited", Assert.Throws<DomainException>(() =>
            employee.Exit(new DateOnly(2026, 12, 1), "Again")).Code);
        Assert.Equal("hr.employee.exited", Assert.Throws<DomainException>(employee.Suspend).Code);
        Assert.Equal("hr.employee.exited", Assert.Throws<DomainException>(employee.Resume).Code);
        Assert.Equal("hr.employee.exited", Assert.Throws<DomainException>(() =>
            employee.Update("Sarah", "Mwakalinga", null, null, "Finance Manager", FinanceId,
                EmploymentType.Permanent, new DateOnly(2019, 3, 4), 4_000m, 800m, 300m, "USD", 24, null)).Code);
    }

    [Fact]
    public void Exit_requires_a_date_after_hire_and_a_reason()
    {
        var employee = NewEmployee(hired: new DateOnly(2024, 1, 1));

        Assert.Equal("hr.employee.exit_date", Assert.Throws<DomainException>(() =>
            employee.Exit(new DateOnly(2023, 12, 31), "Resignation")).Code);
        Assert.Equal("hr.employee.exit_date", Assert.Throws<DomainException>(() =>
            employee.Exit(default, "Resignation")).Code);
        Assert.Equal("hr.employee.exit_reason", Assert.Throws<DomainException>(() =>
            employee.Exit(new DateOnly(2026, 12, 1), " ")).Code);
        Assert.Equal(EmployeeStatus.Active, employee.Status);
    }

    [Fact]
    public void Exited_employees_cannot_receive_leave_or_timesheets()
    {
        var employee = NewEmployee();
        employee.Exit(new DateOnly(2026, 11, 30), "Resignation");

        Assert.Equal("hr.employee.exited", Assert.Throws<DomainException>(() =>
            employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 12, 7),
                new DateOnly(2026, 12, 8), "Break")).Code);
        Assert.Equal("hr.employee.exited", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
                168m, 0m, null)).Code);
    }

    // ----- leave ---------------------------------------------------------

    [Fact]
    public void Leave_is_counted_in_monday_to_friday_working_days()
    {
        var employee = NewEmployee();

        // Friday 4 Dec 2026 to Tuesday 8 Dec 2026: Fri, Mon, Tue = 3 working days.
        var leave = employee.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 8), " Family visit ");

        Assert.Equal(3, leave.Days);
        Assert.Equal(LeaveStatus.Pending, leave.Status);
        Assert.Equal("Family visit", leave.Reason);
        Assert.Equal(employee.Id, leave.EmployeeId);
        Assert.Single(employee.Leave);
    }

    [Fact]
    public void Leave_rejects_invalid_ranges_and_reasons()
    {
        var employee = NewEmployee(hired: new DateOnly(2024, 1, 1));

        Assert.Equal("hr.leave.dates", Assert.Throws<DomainException>(() =>
            employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 12, 8),
                new DateOnly(2026, 12, 7), "Backwards")).Code);
        Assert.Equal("hr.leave.days", Assert.Throws<DomainException>(() =>
            employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 12, 5),
                new DateOnly(2026, 12, 6), "Weekend only")).Code);
        Assert.Equal("hr.leave.start", Assert.Throws<DomainException>(() =>
            employee.RequestLeave(LeaveType.Annual, new DateOnly(2023, 12, 28),
                new DateOnly(2024, 1, 2), "Before hire")).Code);
        Assert.Equal("hr.leave.reason", Assert.Throws<DomainException>(() =>
            employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 12, 7),
                new DateOnly(2026, 12, 7), " ")).Code);
    }

    [Fact]
    public void Leave_pending_can_be_approved_or_rejected_once()
    {
        var employee = NewEmployee();
        var approved = employee.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 11), "Annual leave");
        approved.Approve(Now, " Enjoy ");

        Assert.Equal(LeaveStatus.Approved, approved.Status);
        Assert.Equal("Enjoy", approved.DecisionNote);
        Assert.Equal(Now, approved.DecidedAt);
        Assert.Equal("hr.leave.not_pending", Assert.Throws<DomainException>(() =>
            approved.Approve(Now, null)).Code);
        Assert.Equal("hr.leave.not_pending", Assert.Throws<DomainException>(() =>
            approved.Reject(Now, "Too late")).Code);

        var rejected = employee.RequestLeave(LeaveType.Sick,
            new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14), "Clinic");
        Assert.Equal("hr.leave.note", Assert.Throws<DomainException>(() =>
            rejected.Reject(Now, " ")).Code);
        rejected.Reject(Now, " Cover is required ");

        Assert.Equal(LeaveStatus.Rejected, rejected.Status);
        Assert.Equal("Cover is required", rejected.DecisionNote);
        Assert.Equal("hr.leave.not_pending", Assert.Throws<DomainException>(() =>
            rejected.Approve(Now, null)).Code);
    }

    [Fact]
    public void Leave_can_be_cancelled_only_while_pending_or_approved()
    {
        var employee = NewEmployee();
        var pending = employee.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7), "Personal");
        pending.Cancel();
        Assert.Equal(LeaveStatus.Cancelled, pending.Status);
        Assert.Equal("hr.leave.not_open", Assert.Throws<DomainException>(pending.Cancel).Code);
        Assert.Equal("hr.leave.not_pending", Assert.Throws<DomainException>(() =>
            pending.Approve(Now, null)).Code);

        var rejected = employee.RequestLeave(LeaveType.Annual,
            new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14), "Personal");
        rejected.Reject(Now, "Declined");
        Assert.Equal("hr.leave.not_open", Assert.Throws<DomainException>(rejected.Cancel).Code);
    }

    [Fact]
    public void Approved_annual_leave_days_count_only_approved_annual_leave_for_the_year()
    {
        var employee = NewEmployee();
        employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 8, 3),
            new DateOnly(2026, 8, 7), "Summer").Approve(Now, null);
        employee.RequestLeave(LeaveType.Annual, new DateOnly(2026, 12, 7),
            new DateOnly(2026, 12, 7), "Pending");
        employee.RequestLeave(LeaveType.Sick, new DateOnly(2026, 10, 5),
            new DateOnly(2026, 10, 6), "Flu").Approve(Now, null);
        employee.RequestLeave(LeaveType.Annual, new DateOnly(2027, 1, 4),
            new DateOnly(2027, 1, 8), "Next year").Approve(Now, null);

        Assert.Equal(5, employee.ApprovedAnnualLeaveDays(2026));
        Assert.Equal(5, employee.ApprovedAnnualLeaveDays(2027));
    }

    // ----- timesheets ----------------------------------------------------

    [Fact]
    public void Timesheet_create_starts_draft_and_normalises_hours_and_notes()
    {
        var employee = NewEmployee();

        var sheet = employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168.126m, 4.004m, " Site inspections ");

        Assert.Equal(TimesheetStatus.Draft, sheet.Status);
        Assert.Equal(168.13m, sheet.HoursWorked);
        Assert.Equal(4m, sheet.OvertimeHours);
        Assert.Equal("Site inspections", sheet.Notes);
        Assert.Equal(employee.Id, sheet.EmployeeId);
        Assert.Single(employee.Timesheets);
    }

    [Fact]
    public void Timesheet_rejects_invalid_hours_and_periods()
    {
        var employee = NewEmployee(hired: new DateOnly(2024, 1, 1));

        Assert.Equal("hr.timesheet.period", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 1),
                168m, 0m, null)).Code);
        Assert.Equal("hr.timesheet.period", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2023, 12, 1), new DateOnly(2023, 12, 31),
                168m, 0m, null)).Code);
        Assert.Equal("hr.timesheet.hours", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
                401m, 0m, null)).Code);
        Assert.Equal("hr.timesheet.overtime", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
                168m, 201m, null)).Code);
        Assert.Equal("hr.timesheet.total", Assert.Throws<DomainException>(() =>
            employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
                0m, 0m, null)).Code);
    }

    [Fact]
    public void Timesheet_lifecycle_runs_draft_submitted_to_approved_or_rejected()
    {
        var employee = NewEmployee();
        var approved = employee.LogTimesheet(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31),
            176m, 0m, null);
        approved.Update(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), 180m, 2m, " Adjusted ");
        Assert.Equal(180m, approved.HoursWorked);
        Assert.Equal("Adjusted", approved.Notes);

        approved.Submit(Now);
        Assert.Equal(TimesheetStatus.Submitted, approved.Status);
        Assert.Equal(Now, approved.SubmittedAt);
        Assert.Equal("hr.timesheet.locked", Assert.Throws<DomainException>(() =>
            approved.Update(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31),
                160m, 0m, null)).Code);
        Assert.Equal("hr.timesheet.not_draft", Assert.Throws<DomainException>(() =>
            approved.Submit(Now)).Code);
        approved.Approve(Now, " Verified ");
        Assert.Equal(TimesheetStatus.Approved, approved.Status);
        Assert.Equal("Verified", approved.DecisionNote);
        Assert.Equal("hr.timesheet.not_submitted", Assert.Throws<DomainException>(() =>
            approved.Approve(Now, null)).Code);
        Assert.Equal("hr.timesheet.not_submitted", Assert.Throws<DomainException>(() =>
            approved.Reject(Now, "Too late")).Code);

        var rejected = employee.LogTimesheet(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            168m, 0m, null);
        Assert.Equal("hr.timesheet.not_submitted", Assert.Throws<DomainException>(() =>
            rejected.Approve(Now, null)).Code);
        rejected.Submit(Now);
        Assert.Equal("hr.timesheet.note", Assert.Throws<DomainException>(() =>
            rejected.Reject(Now, " ")).Code);
        rejected.Reject(Now, " Missing site diary ");
        Assert.Equal(TimesheetStatus.Rejected, rejected.Status);
        Assert.Equal("Missing site diary", rejected.DecisionNote);
    }

    // ----- math ----------------------------------------------------------

    [Fact]
    public void Working_days_skip_weekends()
    {
        Assert.Equal(0, HrMath.WorkingDays(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6)));
        Assert.Equal(1, HrMath.WorkingDays(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7)));
        Assert.Equal(5, HrMath.WorkingDays(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 11)));
        Assert.Equal(9, HrMath.WorkingDays(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 31)));
        Assert.Equal(0, HrMath.WorkingDays(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 9)));
        Assert.Equal(23, HrMath.WorkingDaysInMonth(2026, 12));
        Assert.Equal(21, HrMath.WorkingDaysInMonth(2026, 11));
    }

    [Fact]
    public void Overlap_working_days_clips_the_leave_to_the_month()
    {
        var start = new DateOnly(2026, 11, 27);
        var end = new DateOnly(2026, 12, 4);

        Assert.Equal(2, HrMath.OverlapWorkingDays(start, end,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
        Assert.Equal(4, HrMath.OverlapWorkingDays(start, end,
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
        Assert.Equal(0, HrMath.OverlapWorkingDays(start, end,
            new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)));
    }

    [Fact]
    public void Monthly_gross_and_allowances_sum_the_salary_components()
    {
        var employee = NewEmployee(baseSalary: 4_200m, housing: 840m, transport: 320m);

        Assert.Equal(5_360m, HrMath.MonthlyGross(employee));
        Assert.Equal(1_160m, HrMath.MonthlyAllowances(employee));
    }

    [Fact]
    public void Unpaid_deduction_is_prorated_by_working_days_and_capped_at_gross()
    {
        Assert.Equal(0m, HrMath.UnpaidDeduction(0m, 23, 5));
        Assert.Equal(0m, HrMath.UnpaidDeduction(3_120m, 0, 5));
        Assert.Equal(0m, HrMath.UnpaidDeduction(3_120m, 23, 0));
        Assert.Equal(678.26m, HrMath.UnpaidDeduction(3_120m, 23, 5));
        Assert.Equal(1_000m, HrMath.UnpaidDeduction(1_000m, 23, 23));
        Assert.Equal(1_000m, HrMath.UnpaidDeduction(1_000m, 23, 40));
        Assert.Equal(0.13m, HrMath.Round(0.125m));
    }
}
