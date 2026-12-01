using Rems.SharedKernel.Domain;

namespace Rems.Core.Domain;

/// <summary>
/// Single-row application profile. Branding is data, never compiled, so the product
/// name can be changed at runtime without a deployment.
/// </summary>
public sealed class AppProfile : Entity
{
    public const string DefaultProductName = "Real Estate Management System";
    public const string DefaultShortName = "REMS";

    public string ProductName { get; set; } = DefaultProductName;
    public string ProductShortName { get; set; } = DefaultShortName;
    public string Tagline { get; set; } = "Developments, sales and operations in one platform.";
    public string PrimaryColor { get; set; } = "#0f766e";
    public string AccentColor { get; set; } = "#f59e0b";
    public string? LogoUrl { get; set; }
    public string? SupportEmail { get; set; }
    public string DefaultLocale { get; set; } = "en-GB";
    public string TimeZone { get; set; } = "UTC";
    public int FiscalYearStartMonth { get; set; } = 1;
    public bool RequireExplicitModuleAssignment { get; set; } = true;
    public DateTimeOffset? UpdatedAt { get; set; }
}
