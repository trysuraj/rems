using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Rems.Infrastructure.Security;
using Rems.SharedKernel.Abstractions;

namespace Rems.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef` when no host has been built.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<RemsDbContext>
{
    public RemsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("REMS_CONNECTION")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=RemsDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<RemsDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        return new RemsDbContext(
            options,
            new SystemClock(),
            new AnonymousCurrentUser(),
            new AesGcmSecretProtector(configuration));
    }
}
