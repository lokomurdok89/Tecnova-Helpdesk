using Helpdesk.Api.Controllers;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Persistence.Configuration;
using Helpdesk.Infrastructure.Persistence.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;

namespace Helpdesk.Api.Tests.Identity;

internal sealed class IdentityApiFixture : IDisposable
{
    public const string FirstEmail = "first@example.test";
    public const string SecondEmail = "second@example.test";
    public const string SupportAlias = "demo.support";
    public string FirstPassword { get; } = RandomSecret();
    public string SecondPassword { get; } = RandomSecret();
    public string SupportPassword { get; } = RandomSecret();
    public string SigningKey { get; } = RandomSecret();
    public string DatabasePath { get; } = Path.Combine(AppContext.BaseDirectory, $"http-{Guid.NewGuid():N}.sqlite");

    public static string RandomSecret(int bytes = 32) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));

    public HelpdeskDbContext Open()
    {
        var builder = new DbContextOptionsBuilder<HelpdeskDbContext>();
        HelpdeskSqlite.Configure(builder, DatabasePath);
        return new HelpdeskDbContext(builder.Options);
    }

    public async Task MigrateAsync()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
    }

    public async Task<List<UserAccount>> ReadUsersAsync()
    {
        await using var db = Open();
        return await db.Users.AsNoTracking().OrderBy(user => user.Role).ThenBy(user => user.Email).ToListAsync();
    }

    public WebApplicationFactory<AuthController> CreateHost(string environment = "Development",
        bool probe = false, Dictionary<string, string?>? overrides = null, ILoggerProvider? logs = null,
        Action<IServiceCollection>? configureServices = null, bool useFixtureUsers = true)
    {
        var values = new Dictionary<string, string?>
        {
            ["HELPDESK_SQLITE_PATH"] = DatabasePath,
            ["Jwt:SigningKey"] = SigningKey
        };
        if (useFixtureUsers)
        {
            values["DemoUsers:First:Email"] = FirstEmail;
            values["DemoUsers:First:Password"] = FirstPassword;
            values["DemoUsers:Second:Email"] = SecondEmail;
            values["DemoUsers:Second:Password"] = SecondPassword;
            values["DemoUsers:Support:Password"] = SupportPassword;
        }
        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                values[key] = value;
            }
        }

        return new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(values));
            if (logs is not null)
            {
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            }

            if (probe)
            {
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<ResourceProbe>();
                    services.AddControllers().AddApplicationPart(typeof(ProtectedProbeController).Assembly);
                });
            }

            if (configureServices is not null)
            {
                builder.ConfigureServices(configureServices);
            }
        });
    }

    public void Dispose()
    {
        using var db = Open();
        SqliteConnection.ClearPool((SqliteConnection)db.Database.GetDbConnection());
        File.Delete(DatabasePath);
    }
}
