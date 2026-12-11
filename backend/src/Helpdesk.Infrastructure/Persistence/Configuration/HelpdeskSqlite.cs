using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Persistence.Configuration;

public static class HelpdeskSqlite
{
    public static void Configure(DbContextOptionsBuilder options, string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (databasePath == ":memory:")
        {
            throw new ArgumentException("A SQLite file path is required.", nameof(databasePath));
        }

        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath),
            ForeignKeys = true
        };

        options.UseSqlite(connection.ToString());
    }
}
