using Helpdesk.Api.Contracts.Requests;
using Helpdesk.Api.Contracts.Requests.Comments;
using Helpdesk.Api.Contracts.Requests.Tickets;
using Helpdesk.Api.Contracts.Responses;
using Helpdesk.Api.Contracts.Responses.Comments;
using Helpdesk.Api.Contracts.Responses.Tickets;
using Helpdesk.Api.Controllers;
using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Helpdesk.Api.OpenApi;

internal static class HelpdeskExamples
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTime CreatedAt = new(2030, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TicketResponse TicketSample = new(42, "Impresora sin red",
        "La impresora no responde desde ayer.", nameof(TicketPriority.High), nameof(TicketStatus.Open),
        CreatedAt, CreatedAt, "usuario-42");
    private static readonly CommentResponse CommentSample = new(7, TicketSample.Id, "Se revisó la conexión.",
        CreatedAt.AddMinutes(3), TicketSample.CreatedBy);

    public static (JsonNode? Request, JsonNode? Response, (string Field, string Message)? Validation) For(MethodInfo method)
    {
        var edited = TicketSample with { Priority = nameof(TicketPriority.Critical), UpdatedAt = CreatedAt.AddMinutes(2) };
        var titleValidation = ("title", $"El título debe tener entre {Ticket.MinTitleLength} y {Ticket.MaxTitleLength} caracteres.");
        return (method.DeclaringType?.Name, method.Name) switch
        {
            (nameof(AuthController), nameof(AuthController.Login)) =>
                (Json(new LoginRequest { Email = "demo@example.test", Password = "<contraseña-local>" }),
                    Json(new LoginResponse("<JWT>", CreatedAt.AddMinutes(30))), ("email", "El correo es obligatorio.")),
            (nameof(SessionController), nameof(SessionController.Get)) =>
                (null, Json(new SessionResponse(TicketSample.CreatedBy, "Solicitante", nameof(UserRole.Requester))), null),
            (nameof(DashboardController), nameof(DashboardController.Get)) =>
                (null, Json(new DashboardResponse(1, 0, Counts<TicketStatus>(TicketSample.Status),
                    Counts<TicketPriority>(TicketSample.Priority),
                    [new(TicketSample.Id, TicketSample.Title, TicketSample.Priority, TicketSample.Status, CreatedAt)])), null),
            (nameof(TicketSupportController), nameof(TicketSupportController.Get)) =>
                (null, Json(new TicketSupportResponse(true, false, false, false, true)), null),
            (nameof(TicketSupportController), nameof(TicketSupportController.Assign)) =>
                (null, Json(new TicketSupportResponse(true, true, true, true, true)), null),
            (nameof(TicketSupportController), nameof(TicketSupportController.Revoke)) =>
                (null, Json(new TicketSupportResponse(false, true, true, true, true)), null),
            (nameof(TicketsController), nameof(TicketsController.List)) =>
                (null, Json(new TicketPageResponse(
                    [new(TicketSample.Id, TicketSample.Title, TicketSample.Priority, TicketSample.Status, CreatedAt)], 1, 20, 1)),
                    ("page", "La página debe ser mayor o igual a 1.")),
            (nameof(TicketsController), nameof(TicketsController.Create)) =>
                (Json(TicketRequest(TicketSample)), Json(TicketSample), titleValidation),
            (nameof(TicketsController), nameof(TicketsController.GetById)) =>
                (null, Json(TicketSample), null),
            (nameof(TicketsController), nameof(TicketsController.Edit)) =>
                (Json(TicketRequest(edited)), Json(edited), titleValidation),
            (nameof(TicketsController), nameof(TicketsController.ChangeStatus)) =>
                (Json(new ChangeTicketStatusRequest(nameof(TicketStatus.Closed))),
                    Json(edited with { Status = nameof(TicketStatus.Closed), UpdatedAt = CreatedAt.AddMinutes(4) }),
                    ("status", "El estado no es válido.")),
            (nameof(CommentsController), nameof(CommentsController.List)) =>
                (null, Json(new[] { CommentSample }), ("includeAuthorKind", "El valor no es válido.")),
            (nameof(CommentsController), nameof(CommentsController.Create)) =>
                (Json(new CreateCommentRequest(CommentSample.Comment)), Json(CommentSample),
                    ("comment", $"El comentario debe tener entre {CommentText.MinLength} y {CommentText.MaxLength} caracteres.")),
            _ => (null, null, null)
        };
    }

    private static SaveTicketRequest TicketRequest(TicketResponse sample) =>
        new(sample.Title, sample.Description, sample.Priority);

    private static JsonNode? Json<T>(T example) => JsonSerializer.SerializeToNode(example, JsonOptions);

    internal static JsonNode? HistoricalComment(bool list)
    {
        var postedBySupport = CommentSample with { CreatedBy = "usuario-soporte", AuthorKind = nameof(UserRole.Support) };
        return list ? Json(new[] { postedBySupport }) : Json(postedBySupport);
    }

    private static IReadOnlyDictionary<string, int> Counts<T>(string sample) where T : struct, Enum =>
        Enum.GetNames<T>().ToDictionary(name => name, name => name == sample ? 1 : 0);
}
