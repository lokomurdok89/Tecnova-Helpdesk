:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
GO

SET NOCOUNT ON;
DECLARE @AsOf datetime2(3) = '2026-05-15T12:00:00.000';

CREATE TABLE #Page
(
    Position int IDENTITY(1, 1), Id int, Title nvarchar(120), Status nvarchar(10), Priority nvarchar(8),
    CreatedAt datetime2(3), CreatorName nvarchar(120), CommentCount bigint
);
INSERT #Page EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=1, @PageSize=2;
IF (SELECT COUNT(*) FROM #Page) <> 2
    THROW 51101, N'B1: la primera página debía tener dos filas.', 1;
INSERT #Page EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=2, @PageSize=2;
IF (SELECT COUNT(*) FROM #Page) <> 3
    THROW 51101, N'B1: la segunda página debía añadir una sola fila.', 1;
INSERT #Page EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=3, @PageSize=2;
INSERT #Page EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=2147483647, @PageSize=100;
IF (SELECT COUNT(*) FROM #Page) <> 3 OR EXISTS
(
    SELECT Position, Id, Status, Priority, CreatorName, CommentCount FROM #Page
    EXCEPT
    SELECT Position, Id, Status, Priority, CreatorName, CommentCount
    FROM (VALUES (1, 2, N'Open', N'High', N'Beto', 0),
                 (2, 1, N'Open', N'High', N'Ana', 2),
                 (3, 3, N'Open', N'High', N'Ana', 1)) AS e(Position, Id, Status, Priority, CreatorName, CommentCount)
)
    THROW 51101, N'B1: página, desempate, creador o total de comentarios incorrecto.', 1;
BEGIN TRY
    EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @PageSize=0;
    THROW 51102, N'B1: debía rechazar tamaño de página igual a cero.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() <> 51002 THROW;
END CATCH;
PRINT 'B1 PASS: filtros, paginas, desempate, creador, 0/1/2 comentarios y limites.';

CREATE TABLE #Top (Position int IDENTITY(1, 1), Id int, DisplayName nvarchar(120), TicketCount bigint);
INSERT #Top EXEC dbo.TopTicketCreators @AsOf=@AsOf;
IF (SELECT COUNT(*) FROM #Top) <> 5 OR EXISTS
(
    SELECT Position, Id, DisplayName, TicketCount FROM #Top
    EXCEPT
    SELECT Position, Id, DisplayName, TicketCount
    FROM (VALUES (1, 1, N'Ana', 3), (2, 2, N'Beto', 3), (3, 3, N'Cruz', 2),
                 (4, 4, N'Dina', 2), (5, 5, N'Eli', 1)) AS e(Position, Id, DisplayName, TicketCount)
)
    THROW 51103, N'B2: top, desempate o límites del mes incorrectos.', 1;
PRINT 'B2 PASS: Top 5, dos fronteras UTC y desempate.';

CREATE TABLE #Search
(
    Position int IDENTITY(1, 1), Id int, Title nvarchar(120), Description nvarchar(2000),
    Status nvarchar(10), Priority nvarchar(8), CreatedAt datetime2(3)
);
INSERT #Search EXEC dbo.SearchTickets @Query=N'conexIÓN';
IF (SELECT COUNT(*) FROM #Search) <> 2
    THROW 51104, N'B3: debía encontrar dos coincidencias sin distinguir mayúsculas.', 1;
INSERT #Search EXEC dbo.SearchTickets @Query=N'%';
IF (SELECT COUNT(*) FROM #Search) <> 3
    THROW 51104, N'B3: el porcentaje debía coincidir literalmente con una sola fila.', 1;
INSERT #Search EXEC dbo.SearchTickets @Query=N'conexion';
INSERT #Search EXEC dbo.SearchTickets @Query=N'';
INSERT #Search EXEC dbo.SearchTickets @Query=NULL;
IF (SELECT COUNT(*) FROM #Search) <> 3 OR EXISTS
(
    SELECT Position, Id FROM #Search
    EXCEPT SELECT Position, Id FROM (VALUES (1, 4), (2, 3), (3, 4)) AS e(Position, Id)
)
    THROW 51104, N'B3: búsqueda por título, descripción o patrón literal incorrecta.', 1;
PRINT 'B3 PASS: titulo y descripcion, mayusculas, acentos, porcentaje literal y busqueda vacia.';

CREATE TABLE #Overdue
(
    Position int IDENTITY(1, 1), Id int, Title nvarchar(120), Status nvarchar(10),
    Priority nvarchar(8), CreatedAt datetime2(3)
);
INSERT #Overdue EXEC dbo.ListOverdueTickets @Days=7, @AsOf=@AsOf;
IF (SELECT COUNT(*) FROM #Overdue) <> 4 OR EXISTS
(
    SELECT Position, Id FROM #Overdue
    EXCEPT SELECT Position, Id FROM (VALUES (1, 6), (2, 5), (3, 3), (4, 9)) AS e(Position, Id)
)
    THROW 51105, N'B4: corte exacto, orden o exclusión de Closed incorrectos.', 1;
PRINT 'B4 PASS: corte estricto de 7 dias, orden y exclusion de Closed.';

SET XACT_ABORT OFF;
BEGIN TRANSACTION;

IF (SELECT COUNT(*) FROM sys.key_constraints WHERE [type] = 'PK' AND name IN
        (N'PK_Users', N'PK_Tickets', N'PK_Comments')) <> 3
    THROW 51110, N'A: se esperaban tres claves primarias.', 1;

BEGIN TRY
    INSERT dbo.Users (Email, DisplayName) VALUES (N'ANA@example.test', N'Otro usuario');
    THROW 51106, N'A: se permitió duplicar un correo.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() <> 2627 THROW;
END CATCH;

BEGIN TRY
    INSERT dbo.Tickets (Title, Description, Priority, Status, CreatedAt, UpdatedAt, CreatedBy)
    VALUES (N'Usuario ausente', N'Este usuario no debe existir.', N'High', N'Open', @AsOf, @AsOf, -1);
    THROW 51107, N'A: se permitió un ticket sin un autor existente.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() <> 547 OR ERROR_MESSAGE() NOT LIKE N'%FK_Tickets_Users%' THROW;
END CATCH;

BEGIN TRY
    INSERT dbo.Comments (TicketId, [Text], CreatedAt, CreatedBy)
    VALUES (-1, N'Ticket que no existe.', @AsOf, 1);
    THROW 51108, N'A: se permitió un comentario sin ticket existente.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() <> 547 OR ERROR_MESSAGE() NOT LIKE N'%FK_Comments_Tickets%' THROW;
END CATCH;

BEGIN TRY
    INSERT dbo.Comments (TicketId, [Text], CreatedAt, CreatedBy)
    VALUES (1, N'Autor que no existe.', @AsOf, -1);
    THROW 51109, N'A: se permitió un comentario sin autor existente.', 1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() <> 547 OR ERROR_MESSAGE() NOT LIKE N'%FK_Comments_Users%' THROW;
END CATCH;

ROLLBACK TRANSACTION;
PRINT 'A PASS: tres claves primarias, correo unico y tres claves foraneas aplicadas.';
PRINT 'RESULTADO: 5 bloques de comprobacion aprobados.';
