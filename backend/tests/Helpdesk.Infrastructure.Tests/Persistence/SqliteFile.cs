using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Persistence.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Tests.Persistence;

internal sealed class SqliteFile : IDisposable
{
    private readonly DbContextOptions<HelpdeskDbContext> options;

    public SqliteFile()
    {
        Path = System.IO.Path.Combine(AppContext.BaseDirectory, $"helpdesk-{Guid.NewGuid():N}.sqlite");
        var builder = new DbContextOptionsBuilder<HelpdeskDbContext>();
        HelpdeskSqlite.Configure(builder, Path);
        options = builder.Options;
    }

    public string Path { get; }

    public HelpdeskDbContext Open() => new(options);

    public void ClearPool()
    {
        using var db = Open();
        SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());
    }

    public void Dispose()
    {
        ClearPool();
        File.Delete(Path);
    }
}
