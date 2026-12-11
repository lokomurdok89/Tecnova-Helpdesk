using Helpdesk.Api.Contracts.Requests;
using Helpdesk.Api.Contracts.Requests.Comments;
using Helpdesk.Api.Contracts.Requests.Tickets;
using Helpdesk.Api.Contracts.Responses;
using Helpdesk.Api.Contracts.Responses.Comments;
using Helpdesk.Api.Contracts.Responses.Tickets;
using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Text.Json.Nodes;

namespace Helpdesk.Api.OpenApi;

internal sealed class HelpdeskSchemaFilter : ISchemaFilter
{
    public void Apply(IOpenApiSchema apiSchema, SchemaFilterContext context)
    {
        if (apiSchema is not OpenApiSchema schema)
        {
            return;
        }

        switch (context.Type)
        {
            case var type when type == typeof(LoginRequest):
                RequireText(schema, "email", 1);
                RequireText(schema, "password", 1);
                break;
            case var type when type == typeof(SaveTicketRequest):
                RequireText(schema, "title", Ticket.MinTitleLength, Ticket.MaxTitleLength);
                RequireText(schema, "description", Ticket.MinDescriptionLength, Ticket.MaxDescriptionLength);
                UseEnum<TicketPriority>(RequireText(schema, "priority"));
                break;
            case var type when type == typeof(ChangeTicketStatusRequest):
                UseEnum<TicketStatus>(RequireText(schema, "status"));
                break;
            case var type when type == typeof(CreateCommentRequest):
                RequireText(schema, "comment", CommentText.MinLength, CommentText.MaxLength);
                break;
            case var type when type == typeof(TicketResponse) || type == typeof(TicketListItemResponse):
                UseEnum<TicketPriority>(RequireText(schema, "priority"));
                UseEnum<TicketStatus>(RequireText(schema, "status"));
                RequireResponseProperties(schema);
                break;
            case var type when type == typeof(CommentResponse):
                RequireResponseProperties(schema);
                UseEnum<UserRole>(RequireText(schema, "authorKind"));
                schema.Required!.Remove("authorKind");
                break;
            case var type when type == typeof(SessionResponse):
                UseEnum<UserRole>(RequireText(schema, "role"));
                RequireResponseProperties(schema);
                break;
            case var type when type == typeof(DashboardResponse):
                schema.Properties!["byStatus"] = Distribution<TicketStatus>();
                schema.Properties["byPriority"] = Distribution<TicketPriority>();
                RequireResponseProperties(schema);
                break;
            case var type when type == typeof(LoginResponse) || type == typeof(TicketPageResponse) ||
                type == typeof(TicketSupportResponse):
                RequireResponseProperties(schema);
                break;
        }
    }

    internal static void UseEnum<T>(OpenApiSchema schema) where T : struct, Enum =>
        schema.Enum = Enum.GetNames<T>().Select(name => (JsonNode)JsonValue.Create(name)!).ToList();

    private static void RequireResponseProperties(OpenApiSchema schema) =>
        schema.Required = schema.Properties!.Keys.ToHashSet(StringComparer.Ordinal);

    private static OpenApiSchema Distribution<T>() where T : struct, Enum => new()
    {
        Type = JsonSchemaType.Object,
        Required = Enum.GetNames<T>().ToHashSet(StringComparer.Ordinal),
        AdditionalPropertiesAllowed = false,
        Properties = Enum.GetNames<T>().ToDictionary(name => name,
            _ => (IOpenApiSchema)new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32", Minimum = "0" })
    };

    private static OpenApiSchema RequireText(OpenApiSchema schema, string property, int? min = null, int? max = null)
    {
        schema.Required ??= new HashSet<string>();
        schema.Required.Add(property);
        var text = (OpenApiSchema)schema.Properties![property];
        text.Type = JsonSchemaType.String;
        text.MinLength = min;
        text.MaxLength = max;
        return text;
    }
}
