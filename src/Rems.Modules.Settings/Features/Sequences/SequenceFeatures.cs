using Microsoft.EntityFrameworkCore;
using Rems.Core.Persistence;
using Rems.Modules.Settings.Domain;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;
using Rems.SharedKernel.Results;

namespace Rems.Modules.Settings.Features.Sequences;

public sealed record NumberSequenceDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Module,
    string ModuleName,
    string Pattern,
    int Padding,
    int NextNumber,
    string Preview,
    string ResetPolicy,
    string Status,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? ModifiedAt);

internal static class SequenceProjection
{
    public static NumberSequenceDto Detail(NumberSequence sequence, DateOnly today) =>
        new(
            sequence.Id,
            sequence.Code,
            sequence.Name,
            sequence.Description,
            sequence.Module,
            SettingsModules.Name(sequence.Module),
            sequence.Pattern,
            sequence.Padding(),
            sequence.NextNumber,
            sequence.Preview(today.Year, today.Month),
            sequence.ResetPolicy.ToString(),
            sequence.Status.ToString(),
            sequence.ArchivedAt,
            sequence.CreatedAt,
            sequence.ModifiedAt);
}

public sealed record ListNumberSequencesQuery(
    string? Search,
    string? Module,
    NumberResetPolicy? ResetPolicy,
    SettingStatus? Status,
    PageRequest Page) : IQuery<PagedResult<NumberSequenceDto>>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.read";
}

internal sealed class ListNumberSequencesHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<ListNumberSequencesQuery, PagedResult<NumberSequenceDto>>
{
    public async Task<PagedResult<NumberSequenceDto>> Handle(
        ListNumberSequencesQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page;
        var query = db.Set<NumberSequence>().AsNoTracking().AsQueryable();

        if (request.Status.HasValue)
            query = query.Where(s => s.Status == request.Status.Value);
        if (request.ResetPolicy.HasValue)
            query = query.Where(s => s.ResetPolicy == request.ResetPolicy.Value);

        var module = SettingsModules.Normalize(request.Module);
        if (module is not null)
            query = query.Where(s => s.Module == module);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(s =>
                s.Code.Contains(term)
                || s.Name.Contains(term)
                || s.Pattern.Contains(term)
                || s.Module.Contains(term)
                || (s.Description != null && s.Description.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var sequences = await query
            .OrderBy(s => s.Status == SettingStatus.Archived ? 1 : 0)
            .ThenBy(s => s.Code)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(cancellationToken);

        var today = clock.Today;
        return new PagedResult<NumberSequenceDto>(
            sequences.Select(s => SequenceProjection.Detail(s, today)).ToArray(),
            page.SafePage,
            page.SafePageSize,
            total);
    }
}

public sealed record GetNumberSequenceQuery(Guid Id) : IQuery<NumberSequenceDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.read";
}

internal sealed class GetNumberSequenceHandler(IApplicationDbContext db, IClock clock)
    : IQueryHandler<GetNumberSequenceQuery, NumberSequenceDto>
{
    public async Task<NumberSequenceDto> Handle(
        GetNumberSequenceQuery request,
        CancellationToken cancellationToken)
    {
        var sequence = await db.Set<NumberSequence>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Number sequence", request.Id);
        return SequenceProjection.Detail(sequence, clock.Today);
    }
}

public sealed record CreateNumberSequenceCommand(
    string? Code,
    string Name,
    string? Description,
    string? Module,
    string? Pattern,
    int NextNumber,
    NumberResetPolicy ResetPolicy) : ICommand<NumberSequenceDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.create";
}

internal sealed class CreateNumberSequenceValidator : AbstractValidator<CreateNumberSequenceCommand>
{
    public CreateNumberSequenceValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(NumberSequence.MaxCodeLength);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(NumberSequence.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(NumberSequence.MaxDescriptionLength);
        RuleFor(x => x.Pattern).NotEmpty().MaximumLength(NumberPattern.MaxLength);
    }
}

internal sealed class CreateNumberSequenceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<CreateNumberSequenceCommand, NumberSequenceDto>
{
    public async Task<NumberSequenceDto> Handle(
        CreateNumberSequenceCommand request,
        CancellationToken cancellationToken)
    {
        var sequence = NumberSequence.Create(
            request.Code, request.Name, request.Description, request.Module, request.Pattern,
            request.NextNumber, request.ResetPolicy);
        if (await db.Set<NumberSequence>().AnyAsync(s => s.Code == sequence.Code, cancellationToken))
            throw new DomainException("settings.sequence.code", "A number sequence with this code already exists.");

        db.Set<NumberSequence>().Add(sequence);
        await db.SaveChangesAsync(cancellationToken);
        return SequenceProjection.Detail(sequence, clock.Today);
    }
}

public sealed record UpdateNumberSequenceCommand(
    Guid Id,
    string Name,
    string? Description,
    string? Module,
    string? Pattern,
    int NextNumber,
    NumberResetPolicy ResetPolicy) : ICommand<NumberSequenceDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.update";
}

internal sealed class UpdateNumberSequenceValidator : AbstractValidator<UpdateNumberSequenceCommand>
{
    public UpdateNumberSequenceValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(NumberSequence.MaxNameLength);
        RuleFor(x => x.Description).MaximumLength(NumberSequence.MaxDescriptionLength);
        RuleFor(x => x.Pattern).NotEmpty().MaximumLength(NumberPattern.MaxLength);
    }
}

internal sealed class UpdateNumberSequenceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateNumberSequenceCommand, NumberSequenceDto>
{
    public async Task<NumberSequenceDto> Handle(
        UpdateNumberSequenceCommand request,
        CancellationToken cancellationToken)
    {
        var sequence = await db.Set<NumberSequence>()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Number sequence", request.Id);

        sequence.Update(request.Name, request.Description, request.Module, request.Pattern,
            request.NextNumber, request.ResetPolicy);
        await db.SaveChangesAsync(cancellationToken);
        return SequenceProjection.Detail(sequence, clock.Today);
    }
}

public sealed record ArchiveNumberSequenceCommand(Guid Id) : ICommand<NumberSequenceDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.archive";
}

internal sealed class ArchiveNumberSequenceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<ArchiveNumberSequenceCommand, NumberSequenceDto>
{
    public async Task<NumberSequenceDto> Handle(
        ArchiveNumberSequenceCommand request,
        CancellationToken cancellationToken)
    {
        var sequence = await db.Set<NumberSequence>()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Number sequence", request.Id);

        sequence.Archive(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return SequenceProjection.Detail(sequence, clock.Today);
    }
}

public sealed record RestoreNumberSequenceCommand(Guid Id) : ICommand<NumberSequenceDto>, ISecuredRequest
{
    public string? RequiredModule => "settings";
    public string? RequiredPermission => "settings.sequences.restore";
}

internal sealed class RestoreNumberSequenceHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<RestoreNumberSequenceCommand, NumberSequenceDto>
{
    public async Task<NumberSequenceDto> Handle(
        RestoreNumberSequenceCommand request,
        CancellationToken cancellationToken)
    {
        var sequence = await db.Set<NumberSequence>()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Number sequence", request.Id);

        sequence.Restore();
        await db.SaveChangesAsync(cancellationToken);
        return SequenceProjection.Detail(sequence, clock.Today);
    }
}
