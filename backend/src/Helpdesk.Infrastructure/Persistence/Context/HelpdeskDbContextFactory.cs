using Helpdesk.Infrastructure.Persistence.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Helpdesk.Infrastructure.Persistence.Context;

public sealed class HelpdeskDbContextFactory : IDesignTimeDbContextFactory<HelpdeskDbContext>
{
    public HelpdeskDbContext CreateDbContext(string[] args)
    {
        var path = Environment.GetEnvironmentVariable("HELPDESK_SQLITE_PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Set HELPDESK_SQLITE_PATH to the local SQLite file path.");
        }

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>();
        HelpdeskSqlite.Configure(options, path);
        return new HelpdeskDbContext(options.Options);
    }
}
