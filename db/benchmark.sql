:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name IN
    (N'IX_Tickets_Status_Priority_CreatedAt_Id', N'IX_Comments_TicketId'))
    THROW 51005, N'La línea base exige que aún no existan los dos índices propuestos.', 1;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @OwnerId int = (SELECT Id FROM dbo.Users WHERE Email = N'ana@example.test');
IF @OwnerId IS NULL
    THROW 51006, N'Carga primero los fixtures del ejercicio.', 1;
DECLARE @BaseTime datetime2(3) = '2026-04-01T00:00:00.000';
DECLARE @NewTickets table (Id int NOT NULL);

WITH Digits AS
(
    SELECT n FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS v(n)
),
Numbers AS
(
    SELECT a.n + 10 * b.n + 100 * c.n + 1000 * d.n + 10000 * e.n AS n
    FROM Digits AS a CROSS JOIN Digits AS b CROSS JOIN Digits AS c CROSS JOIN Digits AS d CROSS JOIN Digits AS e
)
INSERT dbo.Tickets (Title, Description, Priority, Status, CreatedAt, UpdatedAt, CreatedBy)
OUTPUT inserted.Id INTO @NewTickets (Id)
SELECT CONCAT(N'Ticket de rendimiento ', n), N'Fila sintética para medir lecturas lógicas.',
       CASE WHEN n % 97 = 0 THEN N'High' ELSE N'Low' END,
       CASE WHEN n % 5 = 0 THEN N'Open' ELSE N'Closed' END,
       DATEADD(minute, n, @BaseTime), DATEADD(minute, n, @BaseTime), @OwnerId
FROM Numbers
WHERE n < 30000;

INSERT dbo.Comments (TicketId, [Text], CreatedAt, CreatedBy)
SELECT t.Id, CONCAT(N'Comentario de rendimiento ', c.n), DATEADD(day, 30, @BaseTime), @OwnerId
FROM @NewTickets AS t
CROSS JOIN (VALUES (1), (2)) AS c(n);

SELECT
    (SELECT COUNT_BIG(*) FROM dbo.Tickets) AS Tickets,
    (SELECT COUNT_BIG(*) FROM dbo.Comments) AS Comments;

PRINT 'BASELINE (sin indices propuestos)';
SET STATISTICS IO, TIME, XML ON;
EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=1, @PageSize=20;
SET STATISTICS IO, TIME, XML OFF;
GO

:r indexes.sql

PRINT 'INDEXED (con los dos indices propuestos)';
SET STATISTICS IO, TIME, XML ON;
EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=1, @PageSize=20;
SET STATISTICS IO, TIME, XML OFF;

SELECT s.name AS StatisticName, p.rows AS [Rows], p.rows_sampled AS SampledRows
FROM sys.stats AS s
CROSS APPLY sys.dm_db_stats_properties(s.object_id, s.stats_id) AS p
WHERE (s.object_id = OBJECT_ID(N'dbo.Tickets') AND s.name = N'IX_Tickets_Status_Priority_CreatedAt_Id')
   OR (s.object_id = OBJECT_ID(N'dbo.Comments') AND s.name = N'IX_Comments_TicketId')
ORDER BY s.name;

ROLLBACK TRANSACTION;
PRINT 'ROLLBACK: se conservan los fixtures originales; no quedan los indices propuestos.';
