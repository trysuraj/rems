using Microsoft.EntityFrameworkCore;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core.Features.Settings;

public sealed record ProfileDto(
    string ProductName,
    string ProductShortName,
    string Tagline,
    string PrimaryColor,
    string AccentColor,
    string? LogoUrl,
    string? SupportEmail,
    string DefaultLocale,
    string TimeZone,
    int FiscalYearStartMonth,
    bool RequireExplicitModuleAssignment,
    DateTimeOffset? UpdatedAt);

public sealed record GetProfileQuery : IQuery<ProfileDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.settings.read";
}

internal sealed class GetProfileHandler(IApplicationDbContext db) : IQueryHandler<GetProfileQuery, ProfileDto>
{
    public async Task<ProfileDto> Handle(GetProfileQuery request, CancellationToken cancellationToken)
    {
        var profile = await db.Set<AppProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken)
            ?? new AppProfile();

        return Map(profile);
    }

    internal static ProfileDto Map(AppProfile p) => new(p.ProductName, p.ProductShortName, p.Tagline,
        p.PrimaryColor, p.AccentColor, p.LogoUrl, p.SupportEmail, p.DefaultLocale, p.TimeZone,
        p.FiscalYearStartMonth, p.RequireExplicitModuleAssignment, p.UpdatedAt);
}

public sealed record UpdateProfileCommand(
    string ProductName,
    string ProductShortName,
    string Tagline,
    string PrimaryColor,
    string AccentColor,
    string? LogoUrl,
    string? SupportEmail,
    string DefaultLocale,
    string TimeZone,
    int FiscalYearStartMonth,
    bool RequireExplicitModuleAssignment) : ICommand<ProfileDto>, ISecuredRequest
{
    public string? RequiredModule => "core";
    public string? RequiredPermission => "core.settings.configure";
}

internal sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.ProductName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.ProductShortName).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Tagline).MaximumLength(240);
        RuleFor(x => x.PrimaryColor).Matches("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$");
        RuleFor(x => x.AccentColor).Matches("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$");
        RuleFor(x => x.DefaultLocale).NotEmpty().MaximumLength(20);
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(80);
        RuleFor(x => x.FiscalYearStartMonth).InclusiveBetween(1, 12);
    }
}

internal sealed class UpdateProfileHandler(IApplicationDbContext db, IClock clock)
    : ICommandHandler<UpdateProfileCommand, ProfileDto>
{
    public async Task<ProfileDto> Handle(UpdateProfileCommand request, CancellationToken cancellationToken)
    {
        var profile = await db.Set<AppProfile>().FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            profile = new AppProfile();
            db.Set<AppProfile>().Add(profile);
        }

        profile.ProductName = request.ProductName.Trim();
        profile.ProductShortName = request.ProductShortName.Trim();
        profile.Tagline = request.Tagline.Trim();
        profile.PrimaryColor = request.PrimaryColor;
        profile.AccentColor = request.AccentColor;
        profile.LogoUrl = request.LogoUrl;
        profile.SupportEmail = request.SupportEmail;
        profile.DefaultLocale = request.DefaultLocale;
        profile.TimeZone = request.TimeZone;
        profile.FiscalYearStartMonth = request.FiscalYearStartMonth;
        profile.RequireExplicitModuleAssignment = request.RequireExplicitModuleAssignment;
        profile.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return GetProfileHandler.Map(profile);
    }
}
