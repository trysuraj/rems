using Rems.SharedKernel.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Hr.Domain;

public enum EmploymentType { Permanent, Contract, PartTime, Intern, Consultant }

public enum EmployeeStatus { Active, Suspended, Exited }

public enum LeaveType { Annual, Sick, Maternity, Paternity, Unpaid, Compassionate, Study }

public enum LeaveStatus { Pending, Approved, Rejected, Cancelled }

public enum TimesheetStatus { Draft, Submitted, Approved, Rejected }

/// <summary>A cost centre that employees belong to.</summary>
public sealed class Department : AggregateRoot
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Employee> Employees { get; set; } = [];

    public static Department Create(string code, string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("hr.department.code", "A department code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("hr.department.name", "A department name is required.");

        return new Department
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = Clean(description),
            IsActive = true
        };
    }

    public void Update(string name, string? description, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("hr.department.name", "A department name is required.");

        Name = name.Trim();
        Description = Clean(description);
        IsActive = isActive;
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// A member of staff with a monthly salary profile, leave history and timesheets.
/// Exited employees keep their record but can no longer receive leave or timesheets.
/// </summary>
public sealed class Employee : AggregateRoot
{
    public string Number { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public EmploymentType EmploymentType { get; set; } = EmploymentType.Permanent;
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
    public DateOnly HireDate { get; set; }
    public DateOnly? ExitDate { get; set; }
    public string? ExitReason { get; set; }
    public decimal BaseSalary { get; set; }
    public decimal HousingAllowance { get; set; }
    public decimal TransportAllowance { get; set; }
    public string Currency { get; set; } = "USD";
    public int AnnualLeaveDays { get; set; } = 21;
    public string? Notes { get; set; }

    public Department? Department { get; set; }
    public ICollection<LeaveRequest> Leave { get; set; } = [];
    public ICollection<Timesheet> Timesheets { get; set; } = [];

    public string FullName => $"{FirstName} {LastName}".Trim();

    public static Employee Create(
        string number,
        string firstName,
        string lastName,
        string? email,
        string? phone,
        string jobTitle,
        Guid departmentId,
        EmploymentType employmentType,
        DateOnly hireDate,
        decimal baseSalary,
        decimal housingAllowance,
        decimal transportAllowance,
        string currency,
        int annualLeaveDays,
        string? notes)
    {
        Validate(firstName, lastName, jobTitle, departmentId, hireDate, baseSalary,
            housingAllowance, transportAllowance, annualLeaveDays);
        if (string.IsNullOrWhiteSpace(number))
            throw new DomainException("hr.employee.number", "An employee number is required.");

        return new Employee
        {
            Number = number.Trim().ToUpperInvariant(),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = NormaliseEmail(email),
            Phone = Clean(phone),
            JobTitle = jobTitle.Trim(),
            DepartmentId = departmentId,
            EmploymentType = employmentType,
            Status = EmployeeStatus.Active,
            HireDate = hireDate,
            BaseSalary = Round(baseSalary),
            HousingAllowance = Round(housingAllowance),
            TransportAllowance = Round(transportAllowance),
            Currency = NormaliseCurrency(currency),
            AnnualLeaveDays = annualLeaveDays,
            Notes = Clean(notes)
        };
    }

    public void Update(
        string firstName,
        string lastName,
        string? email,
        string? phone,
        string jobTitle,
        Guid departmentId,
        EmploymentType employmentType,
        DateOnly hireDate,
        decimal baseSalary,
        decimal housingAllowance,
        decimal transportAllowance,
        string currency,
        int annualLeaveDays,
        string? notes)
    {
        if (Status == EmployeeStatus.Exited)
            throw new DomainException("hr.employee.exited", "An exited employee can no longer be edited.");

        Validate(firstName, lastName, jobTitle, departmentId, hireDate, baseSalary,
            housingAllowance, transportAllowance, annualLeaveDays);

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = NormaliseEmail(email);
        Phone = Clean(phone);
        JobTitle = jobTitle.Trim();
        DepartmentId = departmentId;
        EmploymentType = employmentType;
        HireDate = hireDate;
        BaseSalary = Round(baseSalary);
        HousingAllowance = Round(housingAllowance);
        TransportAllowance = Round(transportAllowance);
        Currency = NormaliseCurrency(currency);
        AnnualLeaveDays = annualLeaveDays;
        Notes = Clean(notes);
    }

    public void Suspend()
    {
        if (Status == EmployeeStatus.Exited)
            throw new DomainException("hr.employee.exited", "An exited employee cannot be suspended.");
        if (Status == EmployeeStatus.Suspended)
            throw new DomainException("hr.employee.suspended", "This employee is already suspended.");

        Status = EmployeeStatus.Suspended;
    }

    public void Resume()
    {
        if (Status == EmployeeStatus.Exited)
            throw new DomainException("hr.employee.exited", "An exited employee cannot be reactivated.");
        if (Status == EmployeeStatus.Active)
            throw new DomainException("hr.employee.active", "This employee is already active.");

        Status = EmployeeStatus.Active;
    }

    public void Exit(DateOnly exitDate, string reason)
    {
        if (Status == EmployeeStatus.Exited)
            throw new DomainException("hr.employee.already_exited", "This employee has already exited.");
        if (exitDate == default)
            throw new DomainException("hr.employee.exit_date", "An exit date is required.");
        if (exitDate < HireDate)
            throw new DomainException("hr.employee.exit_date", "The exit date cannot precede the hire date.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("hr.employee.exit_reason", "An exit reason is required.");

        Status = EmployeeStatus.Exited;
        ExitDate = exitDate;
        ExitReason = reason.Trim();
    }

    public LeaveRequest RequestLeave(
        LeaveType type,
        DateOnly startDate,
        DateOnly endDate,
        string reason)
    {
        EnsureEmployed();
        if (startDate < HireDate)
            throw new DomainException("hr.leave.start", "Leave cannot start before the hire date.");

        var request = LeaveRequest.Create(Id, type, startDate, endDate, reason);
        Leave.Add(request);
        return request;
    }

    public Timesheet LogTimesheet(
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal hoursWorked,
        decimal overtimeHours,
        string? notes)
    {
        EnsureEmployed();
        if (periodStart < HireDate)
            throw new DomainException("hr.timesheet.period", "A timesheet cannot start before the hire date.");

        var sheet = Timesheet.Create(Id, periodStart, periodEnd, hoursWorked, overtimeHours, notes);
        Timesheets.Add(sheet);
        return sheet;
    }

    public int ApprovedAnnualLeaveDays(int year) =>
        Leave.Where(l => l.Type == LeaveType.Annual
                && l.Status == LeaveStatus.Approved
                && l.StartDate.Year == year)
            .Sum(l => l.Days);

    internal static decimal Round(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static string? NormaliseEmail(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    private void EnsureEmployed()
    {
        if (Status == EmployeeStatus.Exited)
            throw new DomainException("hr.employee.exited",
                "An exited employee cannot receive leave or timesheets.");
    }

    private static void Validate(
        string firstName,
        string lastName,
        string jobTitle,
        Guid departmentId,
        DateOnly hireDate,
        decimal baseSalary,
        decimal housingAllowance,
        decimal transportAllowance,
        int annualLeaveDays)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new DomainException("hr.employee.first_name", "A first name is required.");
        if (string.IsNullOrWhiteSpace(lastName))
            throw new DomainException("hr.employee.last_name", "A last name is required.");
        if (string.IsNullOrWhiteSpace(jobTitle))
            throw new DomainException("hr.employee.job_title", "A job title is required.");
        if (departmentId == Guid.Empty)
            throw new DomainException("hr.employee.department", "A department is required.");
        if (hireDate == default)
            throw new DomainException("hr.employee.hire_date", "A hire date is required.");
        if (baseSalary <= 0)
            throw new DomainException("hr.employee.salary", "The base salary must be greater than zero.");
        if (housingAllowance < 0 || transportAllowance < 0)
            throw new DomainException("hr.employee.allowance", "Allowances cannot be negative.");
        if (annualLeaveDays is < 0 or > 60)
            throw new DomainException("hr.employee.leave_days",
                "Annual leave entitlement must be between 0 and 60 days.");
    }

    private static string NormaliseCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "USD" : value.Trim().ToUpperInvariant();
}

/// <summary>A leave request that moves from Pending to Approved, Rejected or Cancelled.</summary>
public sealed class LeaveRequest : Entity
{
    public Guid EmployeeId { get; set; }
    public LeaveType Type { get; set; } = LeaveType.Annual;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int Days { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    public string? DecisionNote { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }

    public Employee? Employee { get; set; }

    public static LeaveRequest Create(
        Guid employeeId,
        LeaveType type,
        DateOnly startDate,
        DateOnly endDate,
        string reason)
    {
        if (startDate == default || endDate == default)
            throw new DomainException("hr.leave.dates", "Leave start and end dates are required.");
        if (endDate < startDate)
            throw new DomainException("hr.leave.dates", "Leave cannot end before it starts.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("hr.leave.reason", "A leave reason is required.");

        var days = Rems.Modules.Hr.Features.Shared.HrMath.WorkingDays(startDate, endDate);
        if (days <= 0)
            throw new DomainException("hr.leave.days",
                "The requested range does not contain any working days.");

        return new LeaveRequest
        {
            EmployeeId = employeeId,
            Type = type,
            StartDate = startDate,
            EndDate = endDate,
            Days = days,
            Reason = reason.Trim(),
            Status = LeaveStatus.Pending
        };
    }

    public void Approve(DateTimeOffset now, string? note)
    {
        if (Status != LeaveStatus.Pending)
            throw new DomainException("hr.leave.not_pending", "Only a pending leave request can be approved.");

        Status = LeaveStatus.Approved;
        DecisionNote = Employee.Clean(note);
        DecidedAt = now;
    }

    public void Reject(DateTimeOffset now, string note)
    {
        if (Status != LeaveStatus.Pending)
            throw new DomainException("hr.leave.not_pending", "Only a pending leave request can be rejected.");
        if (string.IsNullOrWhiteSpace(note))
            throw new DomainException("hr.leave.note", "A rejection note is required.");

        Status = LeaveStatus.Rejected;
        DecisionNote = note.Trim();
        DecidedAt = now;
    }

    public void Cancel()
    {
        if (Status is not (LeaveStatus.Pending or LeaveStatus.Approved))
            throw new DomainException("hr.leave.not_open",
                "Only a pending or approved leave request can be cancelled.");

        Status = LeaveStatus.Cancelled;
    }
}

/// <summary>A monthly timesheet that moves from Draft to Submitted, then Approved or Rejected.</summary>
public sealed class Timesheet : Entity
{
    public Guid EmployeeId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal HoursWorked { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Notes { get; set; }
    public TimesheetStatus Status { get; set; } = TimesheetStatus.Draft;
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }

    public Employee? Employee { get; set; }

    public static Timesheet Create(
        Guid employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal hoursWorked,
        decimal overtimeHours,
        string? notes)
    {
        Validate(periodStart, periodEnd, hoursWorked, overtimeHours);

        return new Timesheet
        {
            EmployeeId = employeeId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            HoursWorked = Employee.Round(hoursWorked),
            OvertimeHours = Employee.Round(overtimeHours),
            Notes = Employee.Clean(notes),
            Status = TimesheetStatus.Draft
        };
    }

    public void Update(
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal hoursWorked,
        decimal overtimeHours,
        string? notes)
    {
        if (Status != TimesheetStatus.Draft)
            throw new DomainException("hr.timesheet.locked", "Only a draft timesheet can be changed.");

        Validate(periodStart, periodEnd, hoursWorked, overtimeHours);

        PeriodStart = periodStart;
        PeriodEnd = periodEnd;
        HoursWorked = Employee.Round(hoursWorked);
        OvertimeHours = Employee.Round(overtimeHours);
        Notes = Employee.Clean(notes);
    }

    public void Submit(DateTimeOffset now)
    {
        if (Status != TimesheetStatus.Draft)
            throw new DomainException("hr.timesheet.not_draft", "Only a draft timesheet can be submitted.");

        Status = TimesheetStatus.Submitted;
        SubmittedAt = now;
    }

    public void Approve(DateTimeOffset now, string? note)
    {
        if (Status != TimesheetStatus.Submitted)
            throw new DomainException("hr.timesheet.not_submitted",
                "Only a submitted timesheet can be approved.");

        Status = TimesheetStatus.Approved;
        DecidedAt = now;
        DecisionNote = Employee.Clean(note);
    }

    public void Reject(DateTimeOffset now, string note)
    {
        if (Status != TimesheetStatus.Submitted)
            throw new DomainException("hr.timesheet.not_submitted",
                "Only a submitted timesheet can be rejected.");
        if (string.IsNullOrWhiteSpace(note))
            throw new DomainException("hr.timesheet.note", "A rejection note is required.");

        Status = TimesheetStatus.Rejected;
        DecidedAt = now;
        DecisionNote = note.Trim();
    }

    private static void Validate(
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal hoursWorked,
        decimal overtimeHours)
    {
        if (periodStart == default || periodEnd == default)
            throw new DomainException("hr.timesheet.period", "Timesheet period dates are required.");
        if (periodEnd < periodStart)
            throw new DomainException("hr.timesheet.period", "The period cannot end before it starts.");
        if (hoursWorked is < 0 or > 400)
            throw new DomainException("hr.timesheet.hours", "Regular hours must be between 0 and 400.");
        if (overtimeHours is < 0 or > 200)
            throw new DomainException("hr.timesheet.overtime", "Overtime hours must be between 0 and 200.");
        if (hoursWorked + overtimeHours <= 0)
            throw new DomainException("hr.timesheet.total", "A timesheet must record some hours.");
    }
}
