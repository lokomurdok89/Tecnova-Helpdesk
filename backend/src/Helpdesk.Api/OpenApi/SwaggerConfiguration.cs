using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;

namespace Helpdesk.Api.OpenApi;

internal static class SwaggerConfiguration
{
    private const string DocumentName = "v1";

    public static void AddHelpdeskSwagger(this WebApplicationBuilder builder)
    {
        if (!IsEnabled(builder.Environment))
        {
            return;
        }

        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(DocumentName, new OpenApiInfo { Title = "Tecnova Helpdesk", Version = DocumentName });
            options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });
            options.DescribeAllParametersInCamelCase();
            options.SupportNonNullableReferenceTypes();
            options.SchemaFilter<HelpdeskSchemaFilter>();
            options.OperationFilter<HelpdeskOperationFilter>();
        });
    }

    public static void UseHelpdeskSwagger(this WebApplication app)
    {
        if (!IsEnabled(app.Environment))
        {
            return;
        }

        app.UseSwagger();
        app.UseSwaggerUI(options => options.SwaggerEndpoint($"./{DocumentName}/swagger.json", "Tecnova Helpdesk"));
    }

    private static bool IsEnabled(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Demo");
}
