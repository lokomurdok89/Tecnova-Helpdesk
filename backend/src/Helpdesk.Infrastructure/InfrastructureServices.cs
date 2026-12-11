using Helpdesk.Application.Abstractions.Authentication;
using Helpdesk.Application.Abstractions.Comments;
using Helpdesk.Application.Abstractions.Persistence;
using Helpdesk.Application.Abstractions.Tickets;
using Helpdesk.Infrastructure.Authentication;
using Helpdesk.Infrastructure.Configuration;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Persistence.Configuration;
using Helpdesk.Infrastructure.Persistence.Models;
using Helpdesk.Infrastructure.Persistence.Repositories;
using Helpdesk.Infrastructure.Persistence.Seeders;
using Helpdesk.Infrastructure.Persistence.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.Infrastructure;

public static class InfrastructureServices
{
    public static void AddHelpdeskInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(provider => JwtSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddDbContext<HelpdeskDbContext>((provider, options) =>
            HelpdeskSqlite.Configure(options, provider.GetRequiredService<IConfiguration>()["HELPDESK_SQLITE_PATH"]
                ?? throw new InvalidOperationException("Set HELPDESK_SQLITE_PATH to the local SQLite file path.")));
        services.AddScoped<IUserCredentialsVerifier, SqliteUserCredentialsVerifier>();
        services.AddScoped<IAccountDirectory, SqliteAccountDirectory>();
        services.AddScoped<IRequestTransaction, SqliteRequestTransaction>();
        services.AddScoped<ITicketRepository, SqliteTicketRepository>();
        services.AddScoped<ICommentRepository, SqliteCommentRepository>();
        services.AddScoped<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
        services.AddScoped<DataSeeder>();
    }
}
