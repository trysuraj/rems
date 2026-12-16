using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Leave;
using Rems.Modules.Hr.Features.Shared;
using Rems.Modules.Hr.Features.Timesheets;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr.Features.Employees;

public sealed record EmployeeListItemDto(
    Guid Id,
    string Number,
    string FullName,
    string? Email,
    string JobTitle,
    string DepartmentName,
    string EmploymentType,
    string Status,
    DateOnly HireDate,
    decimal MonthlyGross,
    string Currency);

public sealed record EmployeeDto(
    Guid Id,
    string Number,
    string FirstName,
    string LastName,
    string FullName,
    string? Email,
    string? Phone,
    string JobTitle,
    Guid DepartmentId,
    string DepartmentName,
    string EmploymentType,
    string Status,
    DateOnly HireDate,
    DateOnly? ExitDate,
    string? ExitReason,
    decimal BaseSalary,
    decimal HousingAllowance,
    decimal TransportAllowance,
    decimal MonthlyGross,
    string Currency,
    int AnnualLeaveDays,
    int ApprovedLeaveDays,
    int RemainingLeaveDays,
    string? Notes,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<LeaveItemDto> Leave,
    IReadOnlyList<TimesheetItemDto> Timesheets);

internal static class EmployeeProjection
{
    public static EmployeeListItemDto ListItem(Employee employee) =>
        new(
            employee.Id,
            employee.Number,
            employee.FullName,
            employee.Email,
            employee.JobTitle,
            employee.Department?.Name ?? string.Empty,
            employee.EmploymentType.ToString(),
            employee.Status.ToString(),
            employee.HireDate,
            HrMath.MonthlyGross(employee),
            employee.Currency);

    public static EmployeeDto Detail(Employee employee, DateOnly asOf)
    {
        var approved = employee.ApprovedAnnualLeaveDays(asOf.Year);

        return new EmployeeDto(
            employee.Id,
            employee.Number,
            employee.FirstName,
            employee.LastName,
            employee.FullName,
            employee.Email,
            employee.Phone,
            employee.JobTitle,
            employee.DepartmentId,
            employee.Department?.Name ?? string.Empty,
            employee.EmploymentType.ToString(),
            employee.Status.ToString(),
            employee.HireDate,
            employee.ExitDate,
            employee.ExitReason,
            employee.BaseSalary,
            employee.HousingAllowance,
            employee.TransportAllowance,
            HrMath.MonthlyGross(employee),
            employee.Currency,
            employee.AnnualLeaveDays,
            approved,
            Math.Max(0, employee.AnnualLeaveDays - approved),
            employee.Notes,
            employee.CreatedAt,
            employee.Leave
                .OrderByDescending(l => l.StartDate)
                .Select(LeaveProjection.Item)
                .ToArray(),
            employee.Timesheets
                .OrderByDescending(t => t.PeriodStart)
                .Select(TimesheetProjection.Item)
                .ToArray());
    }
}

internal static class EmployeeLoader
{
    public static async Task<Employee> LoadAsync(
        IApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Set<Employee>()
            .Include(e => e.Department)
            .Include(e => e.Leave)
            .Include(e => e.Timesheets)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
        ?? throw new NotFoundException("Employee", id);

    public static async Task<Department> DepartmentAsync(
        IApplicationDbContext db,
        Guid departmentId,
        CancellationToken cancellationToken) =>
        await db.Set<Department>()
            .FirstOrDefaultAsync(d => d.Id == departmentId, cancellationToken)
        ?? throw new NotFoundException("Department", departmentId);
}

public sealed record ListEmployeesQuery(
    string? Search,
    Guid? DepartmentId,
    EmployeeStatus? Status,
    PageRequest Page) : IQuery<PagedResult<EmployeeListItemDto>>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.employees.read";
}

internal sealed class ListEmployeesHandler(IApplicationDbContext db)
    : IQueryHandler<ListEmployeesQuery, PagedResult<EmployeeListItemDto>>
{
    public async Task<PagedResult<EmployeeListItemDto>> Handle(
        ListEmployeesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<Employee>().AsNoTracking().Include(e => e.Department).AsQueryable();

        if (request.DepartmentId.HasValue)
            query = query.Where(e => e.DepartmentId == request.DepartmentId.Value);
        if (request.Status.HasValue) query = query.Where(e => e.Status == request.Status.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(e => e.Number.Contains(term)
                || e.FirstName.Contains(term)
                || e.LastName.Contains(term)
                || e.JobTitle.Contains(term)
                || (e.Email != null && e.Email.Contains(term))
                || (e.Department != null && e.Department.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var employees = await query
            .OrderBy(e => e.Status == EmployeeStatus.Exited)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeListItemDto>(
            employees.Select(EmployeeProjection.ListItem).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetEmployeeQuery(Guid Id) : IQuery<EmployeeDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.employees.read";
}

internal sealed class GetEmployeeHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetEmployeeQuery, EmployeeDto>
{
    public async Task<EmployeeDto> Handle(GetEmployeeQuery request, CancellationToken cancellationToken)
    {
        var employee = await EmployeeLoader.LoadAsync(db, request.Id, cancellationToken);
        return EmployeeProjection.Detail(employee, clock.Today);
    }
}

public sealed record CreateEmployeeCommand(
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string JobTitle,
    Guid DepartmentId,
    EmploymentType EmploymentType,
    DateOnly HireDate,
    decimal BaseSalary,
    decimal HousingAllowance,
    decimal TransportAllowance,
    string Currency,
    int AnnualLeaveDays,
    string? Notes) : ICommand<EmployeeDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.employees.create";
}

internal sealed class CreateEmployeeValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(160)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(120);
        RuleFor(x => x.DepartmentId).NotEmpty();
        RuleFor(x => x.HireDate).NotEmpty();
        RuleFor(x => x.BaseSalary).GreaterThan(0);
        RuleFor(x => x.HousingAllowance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TransportAllowance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.AnnualLeaveDays).InclusiveBetween(0, 60);
        RuleFor(x => x.Notes).MaximumLength(800);
    }
}

internal sealed class CreateEmployeeHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateEmployeeCommand, EmployeeDto>
{
    public async Task<EmployeeDto> Handle(
        CreateEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        var department = await EmployeeLoader.DepartmentAsync(db, request.DepartmentId, cancellationToken);
        if (!department.IsActive)
            throw new DomainException("hr.employee.department.inactive",
                "Employees can only be assigned to an active department.");

        await EnsureEmailAvailableAsync(db, request.Email, null, cancellationToken);

        var number = await HrNumbers.NextEmployeeAsync(db, cancellationToken);
        var employee = Employee.Create(number, request.FirstName, request.LastName, request.Email,
            request.Phone, request.JobTitle, department.Id, request.EmploymentType,
            request.HireDate, request.BaseSalary, request.HousingAllowance,
            request.TransportAllowance, request.Currency, request.AnnualLeaveDays, request.Notes);

        employee.Department = department;
        db.Set<Employee>().Add(employee);
        await db.SaveChangesAsync(cancellationToken);

        return EmployeeProjection.Detail(employee, clock.Today);
    }

    internal static async Task EnsureEmailAvailableAsync(
        IApplicationDbContext db,
        string? email,
        Guid? excludeId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email)) return;

        var normalised = email.Trim().ToLowerInvariant();
        var taken = await db.Set<Employee>().AsNoTracking()
            .AnyAsync(e => e.Email == normalised && (excludeId == null || e.Id != excludeId),
                cancellationToken);
        if (taken)
            throw new DomainException("hr.employee.email.duplicate",
                $"An employee already uses the email {normalised}.");
    }
}

public sealed record UpdateEmployeeCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    string JobTitle,
    Guid DepartmentId,
    EmploymentType EmploymentType,
    DateOnly HireDate,
    decimal BaseSalary,
    decimal HousingAllowance,
    decimal TransportAllowance,
    string Currency,
    int AnnualLeaveDays,
    string? Notes) : ICommand<EmployeeDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.employees.update";
}

internal sealed class UpdateEmployeeValidator : AbstractValidator<UpdateEmployeeCommand>
{
    public UpdateEmployeeValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(160)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(120);
        RuleFor(x => x.DepartmentId).NotEmpty();
        RuleFor(x => x.HireDate).NotEmpty();
        RuleFor(x => x.BaseSalary).GreaterThan(0);
        RuleFor(x => x.HousingAllowance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TransportAllowance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.AnnualLeaveDays).InclusiveBetween(0, 60);
        RuleFor(x => x.Notes).MaximumLength(800);
    }
}

internal sealed class UpdateEmployeeHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateEmployeeCommand, EmployeeDto>
{
    public async Task<EmployeeDto> Handle(
        UpdateEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await EmployeeLoader.LoadAsync(db, request.Id, cancellationToken);
        var department = await EmployeeLoader.DepartmentAsync(db, request.DepartmentId, cancellationToken);
        if (!department.IsActive && department.Id != employee.DepartmentId)
            throw new DomainException("hr.employee.department.inactive",
                "Employees can only be assigned to an active department.");

        await CreateEmployeeHandler.EnsureEmailAvailableAsync(db, request.Email, employee.Id,
            cancellationToken);

        employee.Update(request.FirstName, request.LastName, request.Email, request.Phone,
            request.JobTitle, department.Id, request.EmploymentType, request.HireDate,
            request.BaseSalary, request.HousingAllowance, request.TransportAllowance,
            request.Currency, request.AnnualLeaveDays, request.Notes);

        employee.Department = department;
        await db.SaveChangesAsync(cancellationToken);

        return EmployeeProjection.Detail(employee, clock.Today);
    }
}

public sealed record SetEmployeeStatusCommand(Guid Id, EmployeeStatus Status)
    : ICommand<EmployeeDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => Status == EmployeeStatus.Active
        ? "hr.employees.resume"
        : "hr.employees.suspend";
}

internal sealed class SetEmployeeStatusHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<SetEmployeeStatusCommand, EmployeeDto>
{
    public async Task<EmployeeDto> Handle(
        SetEmployeeStatusCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await EmployeeLoader.LoadAsync(db, request.Id, cancellationToken);

        if (request.Status == EmployeeStatus.Active) employee.Resume();
        else if (request.Status == EmployeeStatus.Suspended) employee.Suspend();
        else
            throw new DomainException("hr.employee.status",
                "Use the exit action to record an employee leaving.");

        await db.SaveChangesAsync(cancellationToken);

        return EmployeeProjection.Detail(employee, clock.Today);
    }
}

public sealed record ExitEmployeeCommand(Guid Id, DateOnly ExitDate, string Reason)
    : ICommand<EmployeeDto>, ISecuredRequest
{
    public string? RequiredModule => "hr";
    public string? RequiredPermission => "hr.employees.exit";
}

internal sealed class ExitEmployeeValidator : AbstractValidator<ExitEmployeeCommand>
{
    public ExitEmployeeValidator()
    {
        RuleFor(x => x.ExitDate).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

internal sealed class ExitEmployeeHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ExitEmployeeCommand, EmployeeDto>
{
    public async Task<EmployeeDto> Handle(
        ExitEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await EmployeeLoader.LoadAsync(db, request.Id, cancellationToken);
        employee.Exit(request.ExitDate, request.Reason);
        await db.SaveChangesAsync(cancellationToken);

        return EmployeeProjection.Detail(employee, clock.Today);
    }
}
