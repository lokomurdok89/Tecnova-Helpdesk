using Helpdesk.Api.Tests.Identity;
using System.Net;
using System.Text.Json;
using Xunit;
using static Helpdesk.Api.Tests.Tickets.TicketsHttp;

namespace Helpdesk.Api.Tests.OpenApi;

public sealed class SwaggerTests
{
    private const string SwaggerUiPath = "/swagger/index.html";
    private const string DocumentPath = "/swagger/v1/swagger.json";

    [Theory]
    [InlineData("Development")]
    [InlineData("Demo")]
    public async Task SwaggerUiAndDocumentAreServedWithoutAToken(string environment)
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost(environment);
        using var client = host.CreateClient();
        using var ui = await client.GetAsync(SwaggerUiPath);
        Assert.Equal(HttpStatusCode.OK, ui.StatusCode);
        Assert.Contains("Swagger UI", await ui.Content.ReadAsStringAsync());
        using var document = await client.GetAsync(DocumentPath);
        Assert.Equal(HttpStatusCode.OK, document.StatusCode);
    }

    [Fact]
    public async Task DocumentDescribesExactlyThirteenOperationsAndTheirAuthenticationAndResponses()
    {
        using var fixture = new IdentityApiFixture();
        await fixture.MigrateAsync();
        using var host = fixture.CreateHost();
        using var client = host.CreateClient();
        using var response = await client.GetAsync(DocumentPath);
        var document = await ReadAsync(response, HttpStatusCode.OK);
        var paths = document.GetProperty("paths");
        const string ticket = "/api/tickets/{id}";
        const string comments = ticket + "/comments";
        const string support = ticket + "/support";
        AssertFields(paths, "/api/auth/login", "/api/session", "/api/dashboard", "/api/tickets", ticket,
            ticket + "/status", comments, support);
        Assert.Equal(13, paths.EnumerateObject().Sum(path => path.Value.EnumerateObject().Count()));
        AssertOperation(paths, "/api/auth/login", "post", anonymous: true, "200", "400", "401", "500");
        AssertOperation(paths, "/api/session", "get", false, "200", "401", "500");
        AssertOperation(paths, "/api/dashboard", "get", false, "200", "401", "500");
        AssertOperation(paths, "/api/tickets", "get", false, "200", "400", "401", "500");
        AssertOperation(paths, "/api/tickets", "post", false, "201", "400", "401", "403", "500");
        AssertOperation(paths, ticket, "get", false, "200", "401", "404", "500");
        AssertOperation(paths, ticket, "put", false, "200", "400", "401", "403", "404", "500");
        AssertOperation(paths, ticket + "/status", "patch", false, "200", "400", "401", "403", "404", "409", "500");
        AssertOperation(paths, comments, "get", false, "200", "400", "401", "404", "500");
        AssertOperation(paths, comments, "post", false, "201", "400", "401", "404", "500");
        AssertOperation(paths, support, "get", false, "200", "401", "404", "500");
        AssertOperation(paths, support, "put", false, "200", "401", "403", "404", "409", "500");
        AssertOperation(paths, support, "delete", false, "200", "401", "403", "404", "500");

        var components = document.GetProperty("components");
        var bearer = components.GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        var schemas = components.GetProperty("schemas");
        var request = schemas.GetProperty("CreateCommentRequest");
        var field = request.GetProperty("properties").GetProperty("comment");
        Assert.Equal("comment", Assert.Single(request.GetProperty("required").EnumerateArray()).GetString());
        Assert.Equal("string", field.GetProperty("type").GetString());
        Assert.Equal(2, field.GetProperty("minLength").GetInt32());
        Assert.Equal(1000, field.GetProperty("maxLength").GetInt32());
        AssertResponseSchema(schemas, "LoginResponse", ("accessToken", "string"), ("expiresAt", "date-time"));
        AssertResponseSchema(schemas, "TicketResponse", ("id", "int32"), ("title", "string"), ("description", "string"),
            ("priority", "string"), ("status", "string"), ("createdAt", "date-time"), ("updatedAt", "date-time"),
            ("createdBy", "string"));
        AssertResponseSchema(schemas, "TicketListItemResponse", ("id", "int32"), ("title", "string"),
            ("priority", "string"), ("status", "string"), ("createdAt", "date-time"));
        AssertResponseSchema(schemas, "TicketPageResponse", ("items", "array"), ("page", "int32"), ("pageSize", "int32"),
            ("total", "int32"));
        AssertResponseSchema(schemas, "CommentResponse", ("id", "int32"), ("ticketId", "int32"), ("comment", "string"),
            ("createdAt", "date-time"), ("createdBy", "string"));
        Assert.Equal("#/components/schemas/TicketListItemResponse", schemas.GetProperty("TicketPageResponse")
            .GetProperty("properties").GetProperty("items").GetProperty("items").GetProperty("$ref").GetString());

        var created = SuccessSchema(paths, comments, "post", "201");
        Assert.Equal("#/components/schemas/CommentResponse", created.GetProperty("$ref").GetString());
        var list = SuccessSchema(paths, comments, "get", "200");
        Assert.Equal("array", list.GetProperty("type").GetString());
        Assert.Equal("#/components/schemas/CommentResponse", list.GetProperty("items").GetProperty("$ref").GetString());
        var tickets = paths.GetProperty("/api/tickets");
        Assert.True(tickets.GetProperty("post").GetProperty("responses").GetProperty("201")
            .GetProperty("headers").TryGetProperty("Location", out _));
        var parameters = tickets.GetProperty("get").GetProperty("parameters").EnumerateArray()
            .ToDictionary(parameter => parameter.GetProperty("name").GetString()!);
        Assert.Equal(new[] { "page", "pageSize", "priority", "q", "status" }, parameters.Keys.Order());
        Assert.Equal(20, parameters["pageSize"].GetProperty("schema").GetProperty("default").GetInt32());
        Assert.All(parameters.Values, parameter => Assert.True(parameter.TryGetProperty("example", out _)));
        Assert.Contains("desde Closed", paths.GetProperty(ticket + "/status").GetProperty("patch").GetProperty("responses")
            .GetProperty("409").GetProperty("description").GetString());
    }

    [Fact]
    public async Task SwaggerUiAndDocumentAreNotMappedInProduction()
    {
        using var fixture = new IdentityApiFixture();
        using var host = fixture.CreateHost("Production");
        using var client = host.CreateClient();
        using var ui = await client.GetAsync(SwaggerUiPath);
        using var document = await client.GetAsync(DocumentPath);
        Assert.Equal(HttpStatusCode.NotFound, ui.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, document.StatusCode);
    }

    private static void AssertOperation(JsonElement paths, string path, string method, bool anonymous,
        params string[] expectedResponses)
    {
        var operation = paths.GetProperty(path).GetProperty(method);
        Assert.False(string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString()));
        if (anonymous)
        {
            Assert.False(operation.TryGetProperty("security", out _));
        }
        else
        {
            AssertFields(Assert.Single(operation.GetProperty("security").EnumerateArray()), "Bearer");
        }

        if (method is "post" or "put" or "patch" && !path.EndsWith("/support", StringComparison.Ordinal))
        {
            var request = operation.GetProperty("requestBody");
            Assert.True(request.GetProperty("required").GetBoolean());
            var input = request.GetProperty("content");
            AssertFields(input, "application/json");
            Assert.NotEmpty(input.GetProperty("application/json").GetProperty("example").EnumerateObject());
        }

        if (path.Contains("{id}", StringComparison.Ordinal))
        {
            var route = Assert.Single(operation.GetProperty("parameters").EnumerateArray(),
                parameter => parameter.GetProperty("in").GetString() == "path");
            Assert.Equal("id", route.GetProperty("name").GetString());
            Assert.Equal(42, route.GetProperty("example").GetInt32());
        }

        var responses = operation.GetProperty("responses");
        AssertFields(responses, expectedResponses);
        foreach (var code in expectedResponses)
        {
            var content = responses.GetProperty(code).GetProperty("content");
            var success = code.StartsWith('2');
            var mediaType = success ? "application/json" : "application/problem+json";
            AssertFields(content, mediaType);
            var media = content.GetProperty(mediaType);
            var isCommentSuccess = success && path.EndsWith("/comments", StringComparison.Ordinal);
            var example = (isCommentSuccess, code, path.EndsWith("/support", StringComparison.Ordinal)) switch
            {
                (true, _, _) => ReadCommentExample(media, method == "get"),
                (false, "409", true) => ReadSupportConflictExamples(media),
                _ => media.GetProperty("example")
            };
            if (success)
            {
                Assert.Equal(path.EndsWith("/comments", StringComparison.Ordinal) && method == "get"
                    ? JsonValueKind.Array : JsonValueKind.Object, example.ValueKind);
                continue;
            }

            var fields = code == "400" ? new[] { "status", "title", "traceId", "errors" } : ["status", "title", "traceId"];
            AssertFields(media.GetProperty("schema").GetProperty("properties"), fields);
            AssertFields(example, fields);
            Assert.Equal(code, example.GetProperty("status").GetRawText());
            Assert.False(string.IsNullOrWhiteSpace(example.GetProperty("traceId").GetString()));
            Assert.Equal(code switch
            {
                "400" => "Error de validación",
                "401" => anonymous ? "Correo o contraseña incorrectos" : "Autenticación requerida",
                "403" => "Acceso denegado",
                "404" => "Ticket no encontrado",
                "409" when path.EndsWith("/support", StringComparison.Ordinal) => "Soporte no disponible",
                "409" => "Transición de estado no permitida",
                "500" => "Error interno del servidor",
                _ => throw new InvalidOperationException($"Unexpected code: {code}")
            }, example.GetProperty("title").GetString());
            if (code == "400")
            {
                var error = Assert.Single(example.GetProperty("errors").EnumerateObject());
                Assert.Equal((path, method) switch
                {
                    ("/api/auth/login", _) => "email",
                    ("/api/tickets", "get") => "page",
                    (_, "patch") => "status",
                    ("/api/tickets/{id}/comments", "get") => "includeAuthorKind",
                    ("/api/tickets/{id}/comments", _) => "comment",
                    _ => "title"
                }, error.Name);
                Assert.False(string.IsNullOrWhiteSpace(Assert.Single(error.Value.EnumerateArray()).GetString()));
            }
        }
    }

    private static JsonElement ReadSupportConflictExamples(JsonElement media)
    {
        var examples = media.GetProperty("examples");
        AssertFields(examples, "unavailable", "ambiguous");
        var ambiguous = examples.GetProperty("ambiguous").GetProperty("value");
        AssertFields(ambiguous, "status", "title", "traceId");
        Assert.Equal(409, ambiguous.GetProperty("status").GetInt32());
        Assert.Equal("No existe un destinatario único de soporte", ambiguous.GetProperty("title").GetString());
        return examples.GetProperty("unavailable").GetProperty("value");
    }

    private static JsonElement ReadCommentExample(JsonElement media, bool list)
    {
        var examples = media.GetProperty("examples");
        var legacy = examples.GetProperty("legacy").GetProperty("value");
        var historical = examples.GetProperty("historicalRole").GetProperty("value");
        Assert.False((list ? legacy[0] : legacy).TryGetProperty("authorKind", out _));
        Assert.Equal("Support", (list ? historical[0] : historical).GetProperty("authorKind").GetString());
        return legacy;
    }

    private static void AssertResponseSchema(JsonElement schemas, string type, params (string Name, string Kind)[] fields)
    {
        var schema = schemas.GetProperty(type);
        var properties = schema.GetProperty("properties");
        var documentFields = fields.Select(field => field.Name);
        if (type == "CommentResponse")
        {
            documentFields = documentFields.Append("authorKind");
        }

        AssertFields(properties, documentFields.ToArray());
        Assert.Equal(fields.Select(field => field.Name).Order(),
            schema.GetProperty("required").EnumerateArray().Select(value => value.GetString()).Order());
        foreach (var (name, kind) in fields)
        {
            var property = properties.GetProperty(name);
            var jsonType = kind switch { "int32" => "integer", "date-time" => "string", _ => kind };
            Assert.Equal(jsonType, property.GetProperty("type").GetString());
            if (kind != jsonType)
            {
                Assert.Equal(kind, property.GetProperty("format").GetString());
            }

            Assert.False(property.TryGetProperty("nullable", out var nullable) && nullable.GetBoolean());
        }
    }

    private static JsonElement SuccessSchema(JsonElement paths, string path, string method, string status) =>
        paths.GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty(status).GetProperty("content")
            .GetProperty("application/json").GetProperty("schema");
}
