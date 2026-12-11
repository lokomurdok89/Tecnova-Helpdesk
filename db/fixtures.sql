:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM dbo.Users) OR EXISTS (SELECT 1 FROM dbo.Tickets) OR EXISTS (SELECT 1 FROM dbo.Comments)
    THROW 51004, N'Los fixtures requieren tablas vacías y no reemplazan datos.', 1;

SET IDENTITY_INSERT dbo.Users ON;
INSERT dbo.Users (Id, Email, DisplayName) VALUES
    (1, N'ana@example.test', N'Ana'), (2, N'beto@example.test', N'Beto'),
    (3, N'cruz@example.test', N'Cruz'), (4, N'dina@example.test', N'Dina'),
    (5, N'eli@example.test', N'Eli'), (6, N'feliz@example.test', N'Feliz'),
    (7, N'gabi@example.test', N'Gabi');
SET IDENTITY_INSERT dbo.Users OFF;

SET IDENTITY_INSERT dbo.Tickets ON;
INSERT dbo.Tickets (Id, Title, Description, Priority, Status, CreatedAt, UpdatedAt, CreatedBy)
SELECT v.Id, v.Title, v.Description, v.Priority, v.Status, v.CreatedAt, v.CreatedAt, v.CreatedBy
FROM (VALUES
    (1, N'Impresora de bodega', N'El equipo no responde desde ayer.', N'High', N'Open', '2026-05-14T10:00:00.000', 1),
    (2, N'Pantalla de recepción', N'La pantalla parpadea cada hora.', N'High', N'Open', '2026-05-14T10:00:00.000', 2),
    (3, N'Conexión de impresora', N'La impresora auxiliar sigue sin red.', N'High', N'Open', '2026-05-01T12:00:00.000', 1),
    (4, N'Informe de red', N'La CONEXIÓN de red llegó al 100%.', N'Low', N'Open', '2026-05-10T12:00:00.000', 1),
    (5, N'Llave de acceso', N'Se repuso el acceso a la oficina.', N'High', N'Resolved', '2026-04-15T12:00:00.000', 2),
    (6, N'Escáner de sobres', N'El escáner pierde hojas al cargar.', N'Medium', N'InProgress', '2026-04-15T11:59:59.999', 1),
    (7, N'Archivo histórico', N'La recuperación del archivo terminó.', N'Critical', N'Closed', '2026-04-01T12:00:00.000', 3),
    (8, N'Control de acceso', N'Se revisa el lector de tarjetas.', N'Medium', N'InProgress', '2026-05-08T12:00:00.000', 3),
    (9, N'Correo de pruebas', N'Los mensajes todavía no llegan.', N'Low', N'Open', '2026-05-08T11:59:59.999', 4),
    (10, N'Portal de oficina', N'Se completó la revisión del portal.', N'High', N'Closed', '2026-05-05T12:00:00.000', 2),
    (11, N'Etiqueta de inventario', N'La etiqueta tiene datos incompletos.', N'Low', N'Open', '2026-05-15T12:00:00.000', 6),
    (12, N'Licencia de pruebas', N'La licencia requiere verificación.', N'Medium', N'Open', '2026-05-12T12:00:00.000', 4),
    (13, N'Reporte de inventario', N'El reporte no incluye los totales.', N'Low', N'Open', '2026-05-13T12:00:00.000', 5),
    (14, N'Cola de impresión', N'La cola se detiene cada mañana.', N'Low', N'Open', '2026-05-11T12:00:00.000', 6),
    (15, N'Alerta de respaldo', N'Se revisó y cerró la alerta.', N'Low', N'Closed', '2026-05-14T12:00:00.000', 3)
) AS v (Id, Title, Description, Priority, Status, CreatedAt, CreatedBy);
SET IDENTITY_INSERT dbo.Tickets OFF;

INSERT dbo.Comments (TicketId, [Text], CreatedAt, CreatedBy) VALUES
    (1, N'Se revisó el cableado.', '2026-05-14T11:00:00.000', 1),
    (1, N'Pendiente de reinicio.', '2026-05-14T11:30:00.000', 2),
    (3, N'Requiere una revisión.', '2026-05-02T08:00:00.000', 1);

COMMIT TRANSACTION;
