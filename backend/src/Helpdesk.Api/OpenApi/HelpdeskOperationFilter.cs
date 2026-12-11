using Helpdesk.Api.Controllers;
using Helpdesk.Api.Errors;
using Helpdesk.Domain.Tickets;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Text.Json.Nodes;

namespace Helpdesk.Api.OpenApi;

internal sealed class HelpdeskOperationFilter : IOperationFilter
{
    private const string Json = "application/json";
    private const string ProblemJson = "application/problem+json";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var allowsAnonymous = context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any();
        operation.Responses ??= new OpenApiResponses();
        var (requestExample, responseExample, validationExample) = HelpdeskExamples.For(context.MethodInfo);
        if (!allowsAnonymous)
        {
            operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = []
            }];
        }

        if (operation.RequestBody is OpenApiRequestBody body)
        {
            body.Required = true;
            body.Content = OnlyJson(body.Content, requestExample);
        }

        foreach (var (code, response) in operation.Responses)
        {
            if (code.StartsWith('2') && response is OpenApiResponse success)
            {
                success.Content = OnlyJson(success.Content, responseExample);
                if (context.MethodInfo.DeclaringType == typeof(CommentsController) &&
                    success.Content?.TryGetValue(Json, out var comments) == true)
                {
                    comments.Example = null;
                    comments.Examples = new Dictionary<string, IOpenApiExample>
                    {
                        ["legacy"] = new OpenApiExample { Summary = "Sin includeAuthorKind", Value = responseExample },
                        ["historicalRole"] = new OpenApiExample
                        {
                            Summary = "Con includeAuthorKind=true, rol al publicar",
                            Value = HelpdeskExamples.HistoricalComment(context.MethodInfo.Name == nameof(CommentsController.List))
                        }
                    };
                }
            }
        }

        if (operation.Responses.ContainsKey("400"))
        {
            operation.Responses["400"] = Problem(400, "Error de validación", validation:
                validationExample ?? ("body", "La solicitud no es válida."));
        }

        operation.Responses["401"] = Problem(401, allowsAnonymous
            ? "Correo o contraseña incorrectos"
            : "Autenticación requerida");
        if (operation.Responses.ContainsKey("403"))
        {
            operation.Responses["403"] = Problem(403, "Acceso denegado",
                "El rol autenticado no tiene permiso para esta acción.");
        }
        if (operation.Responses.ContainsKey("404"))
        {
            operation.Responses["404"] = Problem(404, "Ticket no encontrado", "El ticket no existe o no es visible para este actor.");
        }

        if (operation.Responses.ContainsKey("409"))
        {
            operation.Responses["409"] = context.MethodInfo.DeclaringType == typeof(TicketSupportController)
                ? SupportAssignmentConflict()
                : Problem(409, "Transición de estado no permitida",
                    "Por ejemplo, intentar volver a Open desde Closed. El ticket y su historial no cambian.");
        }

        operation.Responses["500"] = Problem(500, "Error interno del servidor");
        DescribeParameters(operation);

        if (context.MethodInfo.DeclaringType == typeof(TicketsController) &&
            context.MethodInfo.Name == nameof(TicketsController.Create) &&
            operation.Responses["201"] is OpenApiResponse created)
        {
            created.Headers = new Dictionary<string, IOpenApiHeader>
            {
                ["Location"] = new OpenApiHeader
                {
                    Description = "Ruta /api/tickets/{id} del ticket creado.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                }
            };
        }
    }

    private static IDictionary<string, OpenApiMediaType>? OnlyJson(IDictionary<string, OpenApiMediaType>? content,
        JsonNode? example)
    {
        if (content is null || !content.TryGetValue(Json, out var media))
        {
            return content;
        }

        media.Example = example;
        return new Dictionary<string, OpenApiMediaType> { [Json] = media };
    }

    private static OpenApiResponse Problem(int status, string title, string? description = null,
        (string Field, string Message)? validation = null)
    {
        var schema = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string> { "status", "title", "traceId" },
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };
        var example = ProblemExample(status, title);
        if (validation is { } invalid)
        {
            schema.Required.Add("errors");
            schema.Properties["errors"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                AdditionalProperties = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String }
                }
            };
            example["errors"] = new JsonObject { [invalid.Field] = new JsonArray(JsonValue.Create(invalid.Message)) };
        }

        return new OpenApiResponse
        {
            Description = description ?? title,
            Content = new Dictionary<string, OpenApiMediaType> { [ProblemJson] = new() { Schema = schema, Example = example } }
        };
    }

    private static JsonObject ProblemExample(int status, string title) => new()
    {
        ["status"] = status,
        ["title"] = title,
        ["traceId"] = "00000000-0000-4000-8000-000000000001"
    };

    private static OpenApiResponse SupportAssignmentConflict()
    {
        var problem = Problem(409, ApiProblems.SupportUnavailableTitle,
            "Se requiere exactamente una cuenta habilitada con rol Support. Cero o varias cuentas no modifican el ticket.");
        var media = problem.Content![ProblemJson];
        media.Example = null;
        media.Examples = new Dictionary<string, IOpenApiExample>
        {
            ["unavailable"] = new OpenApiExample
            {
                Summary = "Ninguna cuenta de soporte habilitada",
                Value = ProblemExample(409, ApiProblems.SupportUnavailableTitle)
            },
            ["ambiguous"] = new OpenApiExample
            {
                Summary = "Varias cuentas de soporte habilitadas",
                Value = ProblemExample(409, ApiProblems.SupportAmbiguousTitle)
            }
        };
        return problem;
    }

    private static void DescribeParameters(OpenApiOperation operation)
    {
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            if (parameter.In == ParameterLocation.Path && parameter.Name == "id")
            {
                parameter.Example = JsonValue.Create(42);
            }

            if (parameter.In != ParameterLocation.Query || parameter.Schema is not OpenApiSchema schema)
            {
                continue;
            }

            switch (parameter.Name)
            {
                case "status":
                    HelpdeskSchemaFilter.UseEnum<TicketStatus>(schema);
                    parameter.Example = JsonValue.Create(nameof(TicketStatus.Open));
                    break;
                case "priority":
                    HelpdeskSchemaFilter.UseEnum<TicketPriority>(schema);
                    parameter.Example = JsonValue.Create(nameof(TicketPriority.High));
                    break;
                case "q":
                    parameter.Description = "Búsqueda parcial en título o descripción, sin distinguir mayúsculas.";
                    parameter.Example = JsonValue.Create("impresora");
                    break;
                case "page":
                    schema.Minimum = "1";
                    schema.Default = JsonValue.Create(1);
                    parameter.Example = JsonValue.Create(1);
                    break;
                case "pageSize":
                    schema.Minimum = "1";
                    schema.Maximum = "100";
                    schema.Default = JsonValue.Create(20);
                    parameter.Example = JsonValue.Create(20);
                    break;
                case "includeAuthorKind":
                    parameter.Description = "Devuelve authorKind con el rol histórico al publicar. Si se omite o es false, no se añade el campo.";
                    parameter.Example = JsonValue.Create(true);
                    break;
            }
        }
    }
}
