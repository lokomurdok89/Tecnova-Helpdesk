using Helpdesk.Api.Contracts.Requests;
using Helpdesk.Api.Contracts.Requests.Comments;
using Helpdesk.Api.Contracts.Requests.Tickets;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Text.Json;

namespace Helpdesk.Api.Errors;

internal static class ApiProblems
{
    public const string SupportUnavailableTitle = "Soporte no disponible";
    public const string SupportAmbiguousTitle = "No existe un destinatario único de soporte";

    private const string ContentType = "application/problem+json";
    private static readonly Dictionary<string, string> FieldNames = new[]
    {
        nameof(LoginRequest.Email), nameof(LoginRequest.Password),
        nameof(SaveTicketRequest.Title), nameof(SaveTicketRequest.Description), nameof(SaveTicketRequest.Priority),
        nameof(ListTicketsRequest.Status), nameof(ListTicketsRequest.Q), nameof(ListTicketsRequest.Page),
        nameof(ListTicketsRequest.PageSize), nameof(CreateCommentRequest.Comment)
    }.ToDictionary(name => name, JsonNamingPolicy.CamelCase.ConvertName, StringComparer.OrdinalIgnoreCase);

    public static IActionResult FromModelState(ActionContext action)
    {
        var errors = action.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .Select(entry => FieldName(entry.Key))
            .Distinct()
            .ToDictionary(field => field, _ => new[] { "El valor no es válido." });

        return new JsonResult(Create(action.HttpContext, StatusCodes.Status400BadRequest, errors: errors))
        {
            ContentType = ContentType,
            StatusCode = StatusCodes.Status400BadRequest
        };
    }

    public static Task WriteAsync(HttpContext context, int status, string? title = null,
        Dictionary<string, string[]>? errors = null, Exception? exception = null)
    {
        context.Response.StatusCode = status;
        var problem = Create(context, status, title, errors, exception);
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: ContentType,
            cancellationToken: context.RequestAborted);
    }

    public static string FieldName(string path)
    {
        if (path.StartsWith("$.", StringComparison.Ordinal))
        {
            path = path[2..];
        }

        if (FieldNames.TryGetValue(path, out var canonicalName))
        {
            return canonicalName;
        }

        return path is "" or "$" ? "body" : string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    private static ProblemDetails Create(HttpContext context, int status, string? title = null,
        Dictionary<string, string[]>? errors = null, Exception? exception = null)
    {
        var traceId = TraceId(context);
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ApiProblems));
        if (status >= 500)
        {
            logger.LogError("HTTP {StatusCode}. Failure type {FailureType}. TraceId {TraceId}",
                status, exception?.GetType().Name, traceId);
        }
        else
        {
            logger.LogWarning("HTTP {StatusCode}. TraceId {TraceId}", status, traceId);
        }

        var problem = new ProblemDetails { Status = status, Title = title ?? DefaultTitle(status) };
        problem.Extensions["traceId"] = traceId;
        if (status == StatusCodes.Status400BadRequest)
        {
            problem.Extensions["errors"] = errors ?? new Dictionary<string, string[]> { ["body"] = ["La solicitud no es válida."] };
        }

        return problem;
    }

    private static string DefaultTitle(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Error de validación",
        StatusCodes.Status401Unauthorized => "Autenticación requerida",
        StatusCodes.Status403Forbidden => "Acceso denegado",
        StatusCodes.Status404NotFound => "Recurso no encontrado",
        StatusCodes.Status409Conflict => "Transición de estado no permitida",
        StatusCodes.Status500InternalServerError => "Error interno del servidor",
        _ => "Error de solicitud"
    };
}
