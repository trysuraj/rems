using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Rems.Core.Persistence;

namespace Rems.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public string ConnectionString { get; set; } =
        "Server=(localdb)\\MSSQLLocalDB;Database=RemsDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
}

public sealed class SqlConnectionFactory(IOptions<DatabaseOptions> options) : ISqlConnectionFactory
{
    private readonly string _connectionString = options.Value.ConnectionString;

    public IDbConnection Create() => new SqlConnection(_connectionString);
}
