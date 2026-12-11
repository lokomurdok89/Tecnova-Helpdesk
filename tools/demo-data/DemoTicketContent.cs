using Helpdesk.Domain.Tickets;

namespace Tecnova.DemoData;

internal static class DemoTicketContent
{
    public static readonly DateTimeOffset Start = new(2026, 10, 8, 9, 0, 0, TimeSpan.Zero);

    private static readonly (string Subject, string Detail)[] Topics =
    [
        ("Impresora de recepción no responde", "El dispositivo deja los documentos en cola y no imprime después de reiniciar."),
        ("Interrupciones de conexión en almacén", "La conexión inalámbrica se interrumpe al registrar la salida de mercancía."),
        ("Acceso intermitente a la intranet", "La pantalla vuelve al inicio al consultar solicitudes internas del equipo."),
        ("Correo corporativo en espera", "Los mensajes aparecen en borradores y no se entregan al invocar el envío."),
        ("Sincronización del inventario pendiente", "El catálogo muestra el stock de ayer incluso después de actualizar la página."),
        ("Lector de códigos sin respuesta", "El lector se desconecta al registrar etiquetas en la estación del pasillo."),
        ("Vista de pedidos tarda en cargar", "La consulta se queda esperando al abrir el resumen de preparación del día."),
        ("Conexión VPN sin acceso al portal", "La sesión VPN inicia, pero la conexión con el portal interno no queda disponible.")
    ];

    public static (string Title, string Description, TicketStatus Status, TicketPriority Priority, bool Assigned) For(int id)
    {
        return id switch
        {
            1 => ("Impresora de recepción · recorrido de la demo",
                "El personal no puede imprimir comprobantes desde recepción. Se solicita verificación del equipo.",
                TicketStatus.Open, TicketPriority.Critical, false),
            2 => ("Conexión Wi-Fi de expedición",
                "La conexión no permite registrar comprobantes desde la mesa de expedición.",
                TicketStatus.Open, TicketPriority.Critical, false),
            3 => ("Conexión al menú de atención",
                "El equipo de atención no puede abrir la sección de solicitudes con la conexión habitual.",
                TicketStatus.Open, TicketPriority.Critical, true),
            4 => ("Revisión de conexión de respaldo",
                "Se necesita comprobar la conexión para recuperar turnos de forma controlada.",
                TicketStatus.InProgress, TicketPriority.High, true),
            _ => General(id)
        };
    }

    private static (string, string, TicketStatus, TicketPriority, bool) General(int id)
    {
        var topic = Topics[(id - 1) % Topics.Length];
        return ($"{topic.Subject} · caso {id:D5}", topic.Detail, (TicketStatus)((id / 3) % 4),
            (TicketPriority)((id / 2 + id / 7) % 4), id % 5 == 0);
    }

    public static string Comment(int id, int index, bool supportAuthor) => new CommentText((index, supportAuthor) switch
    {
        (0, _) => "Incidencia confirmada. Se adjuntó una descripción de lo observado en el puesto.",
        (1, true) => "Soporte revisó la incidencia y dejó las comprobaciones en curso.",
        (1, false) => "Se repitió la prueba con los mismos pasos; el comportamiento quedó registrado.",
        _ => $"Seguimiento del caso {id:D5}: se actualizará la conversación cuando haya novedades."
    }).Value;
}
