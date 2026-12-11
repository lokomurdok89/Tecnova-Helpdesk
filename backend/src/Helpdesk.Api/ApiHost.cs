using Helpdesk.Api.Errors;
using Helpdesk.Infrastructure.Configuration;
using Helpdesk.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Helpdesk.Api;

internal static class ApiHost
{
    public static void AddHelpdeskApi(this WebApplicationBuilder builder)
    {
        // Log outcomes and trace IDs, not request URLs, token failures, or routine SQL diagnostics.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Authentication.JwtBearer", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);

        builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = ApiProblems.FromModelState;
            options.SuppressMapClientErrors = true;
        });
        builder.Services.AddHealthChecks();
    }

    public static async Task InitializeHelpdeskAsync(this WebApplication app)
    {
        _ = app.Services.GetRequiredService<JwtSettings>();
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Demo"))
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(app.Lifetime.ApplicationStopping);
        }
    }

    public static void MapHelpdeskLiveness(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
}
