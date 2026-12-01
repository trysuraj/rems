using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rems.Core.Access;
using Rems.Core.Domain;
using Rems.Core.Persistence;
using Rems.Infrastructure.Access;
using Rems.Infrastructure.BackgroundServices;
using Rems.Infrastructure.Persistence;
using Rems.Infrastructure.Seeding;
using Rems.Infrastructure.Security;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure;

public static class InfrastructureRegistration
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        var connectionString = configuration.GetConnectionString("Default")
            ?? new DatabaseOptions().ConnectionString;

        services.AddDbContext<RemsDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3));
            options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
        });

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<RemsDbContext>());
        services.AddScoped<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddSingleton<ISecretProtector, AesGcmSecretProtector>();
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<IAccessService, AccessService>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<DatabaseSeeder>();
        services.AddHostedService<ReservationExpiryWorker>();

        return services;
    }
}
