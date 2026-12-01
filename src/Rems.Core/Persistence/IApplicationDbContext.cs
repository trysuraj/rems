using Microsoft.EntityFrameworkCore;

namespace Rems.Core.Persistence;

/// <summary>
/// The single write-side unit of work. Modules depend on this abstraction rather than
/// on the concrete context, which keeps module assemblies free of infrastructure types.
/// There is deliberately no repository layer: handlers query the DbSet directly.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<TEntity> Set<TEntity>() where TEntity : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Read-side connection factory for Dapper projections and list screens.</summary>
public interface ISqlConnectionFactory
{
    System.Data.IDbConnection Create();
}
