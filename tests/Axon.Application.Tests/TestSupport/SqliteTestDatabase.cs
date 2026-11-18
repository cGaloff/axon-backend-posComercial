using Axon.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Axon.Application.Tests.TestSupport;

// Base SQLite en memoria (relacional, se comporta como Postgres) para pruebas que
// cargan un agregado, lo mutan y lo vuelven a guardar — patrón que el proveedor
// EF InMemory no soporta con colecciones hijas. La conexión se mantiene abierta
// mientras viva la base; cada operación usa su propio contexto (como una petición).
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public TenantDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<TenantDbContext>()
            .UseSqlite(_connection)
            .Options;

        return new TenantDbContext(options, new FakeTenantContext());
    }

    public void Dispose() => _connection.Dispose();
}
