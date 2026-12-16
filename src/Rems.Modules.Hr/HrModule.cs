using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rems.Modules.Hr.Domain;
using Rems.Modules.Hr.Features.Dashboard;
using Rems.Modules.Hr.Features.Departments;
using Rems.Modules.Hr.Features.Employees;
using Rems.Modules.Hr.Features.Leave;
using Rems.Modules.Hr.Features.Payroll;
using Rems.Modules.Hr.Features.Timesheets;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Hr;

public static class HrModule
{
    public const string Name = "hr";

    public static IServiceCollection AddHrModule(this IServiceCollection services) => services;

    public static IEndpointRouteBuilder MapHrEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/hr").WithTags("People");

        // ----- dashboard -------------------------------------------------------
        group.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetHrDashboardQuery(), ct)))
            .WithName("GetHrDashboard");

        // ----- departments -----------------------------------------------------
        group.MapGet("/departments", async (string? search, bool? active,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListDepartmentsQuery(
                    search, active, new PageRequest(page ?? 1, pageSize ?? 20)), ct)))
            .WithName("ListDepartments");

        group.MapGet("/departments/options", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListDepartmentOptionsQuery(), ct)))
            .WithName("ListDepartmentOptions");

        group.MapPost("/departments", async (CreateDepartmentCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/hr/departments/{created.Id}", created);
            })
            .WithName("CreateDepartment");

        group.MapPut("/departments/{id:guid}", async (Guid id, UpdateDepartmentCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateDepartment");

        // ----- employees -------------------------------------------------------
        group.MapGet("/employees", async (string? search, Guid? departmentId, string? status,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            {
                EmployeeStatus? employeeStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<EmployeeStatus>(status, true, out var parsed))
                    employeeStatus = parsed;

                return Results.Ok(await sender.Send(new ListEmployeesQuery(
                    search, departmentId, employeeStatus, new PageRequest(page ?? 1, pageSize ?? 20)),
                    ct));
            })
            .WithName("ListEmployees");

        group.MapGet("/employees/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetEmployeeQuery(id), ct)))
            .WithName("GetEmployee");

        group.MapPost("/employees", async (CreateEmployeeCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var created = await sender.Send(command, ct);
                return Results.Created($"/api/v1/hr/employees/{created.Id}", created);
            })
            .WithName("CreateEmployee");

        group.MapPut("/employees/{id:guid}", async (Guid id, UpdateEmployeeCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.Id) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateEmployee");

        group.MapPost("/employees/{id:guid}/status", async (Guid id, EmployeeStatusBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SetEmployeeStatusCommand(id, body.Status), ct)))
            .WithName("SetEmployeeStatus");

        group.MapPost("/employees/{id:guid}/exit", async (Guid id, ExitEmployeeBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ExitEmployeeCommand(id, body.ExitDate, body.Reason), ct)))
            .WithName("ExitEmployee");

        // ----- leave -----------------------------------------------------------
        group.MapGet("/leave", async (string? search, string? status, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                LeaveStatus? leaveStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<LeaveStatus>(status, true, out var parsed))
                    leaveStatus = parsed;

                return Results.Ok(await sender.Send(new ListLeaveQuery(
                    search, leaveStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListLeave");

        group.MapPost("/employees/{id:guid}/leave", async (Guid id, RequestLeaveCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.EmployeeId) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("RequestLeave");

        group.MapPost("/leave/{id:guid}/approve", async (Guid id, ApproveBody body, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveLeaveCommand(id, body.Note), ct)))
            .WithName("ApproveLeave");

        group.MapPost("/leave/{id:guid}/reject", async (Guid id, RejectBody body, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectLeaveCommand(id, body.Note), ct)))
            .WithName("RejectLeave");

        group.MapPost("/leave/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CancelLeaveCommand(id), ct)))
            .WithName("CancelLeave");

        // ----- timesheets ------------------------------------------------------
        group.MapGet("/timesheets", async (string? search, string? status, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                TimesheetStatus? sheetStatus = null;
                if (!string.IsNullOrWhiteSpace(status)
                    && Enum.TryParse<TimesheetStatus>(status, true, out var parsed))
                    sheetStatus = parsed;

                return Results.Ok(await sender.Send(new ListTimesheetsQuery(
                    search, sheetStatus, new PageRequest(page ?? 1, pageSize ?? 20)), ct));
            })
            .WithName("ListTimesheets");

        group.MapPost("/employees/{id:guid}/timesheets", async (Guid id, LogTimesheetCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.EmployeeId) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("LogTimesheet");

        group.MapPut("/timesheets/{id:guid}", async (Guid id, UpdateTimesheetCommand command,
                ISender sender, CancellationToken ct) =>
            {
                if (id != command.TimesheetId) return Results.BadRequest(new { error = "Route id does not match body id." });
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateTimesheet");

        group.MapPost("/timesheets/{id:guid}/submit", async (Guid id, ISender sender,
                CancellationToken ct) =>
                Results.Ok(await sender.Send(new SubmitTimesheetCommand(id), ct)))
            .WithName("SubmitTimesheet");

        group.MapPost("/timesheets/{id:guid}/approve", async (Guid id, ApproveBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ApproveTimesheetCommand(id, body.Note), ct)))
            .WithName("ApproveTimesheet");

        group.MapPost("/timesheets/{id:guid}/reject", async (Guid id, RejectBody body,
                ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RejectTimesheetCommand(id, body.Note), ct)))
            .WithName("RejectTimesheet");

        // ----- payroll prep ----------------------------------------------------
        group.MapGet("/payroll", async (int? year, int? month, string? search,
                int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetPayrollQuery(
                    year, month, search, new PageRequest(page ?? 1, pageSize ?? 50)), ct)))
            .WithName("GetPayroll");

        return app;
    }
}

public sealed record EmployeeStatusBody(EmployeeStatus Status);

public sealed record ExitEmployeeBody(DateOnly ExitDate, string Reason);

public sealed record ApproveBody(string? Note);

public sealed record RejectBody(string Note);
