:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
GO

-- B1: page the matching tickets before joining and counting their comments.
CREATE OR ALTER PROCEDURE dbo.ListTickets
    @Status nvarchar(10),
    @Priority nvarchar(8),
    @Page int = 1,
    @PageSize int = 20
AS
BEGIN
    SET NOCOUNT ON;
    IF @Page IS NULL OR @Page < 1 OR @PageSize IS NULL OR @PageSize NOT BETWEEN 1 AND 100
        THROW 51002, N'La página debe ser positiva y el tamaño debe estar entre 1 y 100.', 1;

    DECLARE @Offset bigint = (CONVERT(bigint, @Page) - 1) * @PageSize;
    WITH TicketPage AS
    (
        SELECT t.Id, t.Title, t.Status, t.Priority, t.CreatedAt, t.CreatedBy
        FROM dbo.Tickets AS t
        WHERE t.Status = @Status AND t.Priority = @Priority
        ORDER BY t.CreatedAt DESC, t.Id DESC
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
    )
    SELECT t.Id, t.Title, t.Status, t.Priority, t.CreatedAt,
           u.DisplayName AS CreatorName,
           SUM(CONVERT(bigint, CASE WHEN c.TicketId IS NULL THEN 0 ELSE 1 END)) AS CommentCount
    FROM TicketPage AS t
    INNER JOIN dbo.Users AS u ON u.Id = t.CreatedBy
    LEFT JOIN dbo.Comments AS c ON c.TicketId = t.Id
    GROUP BY t.Id, t.Title, t.Status, t.Priority, t.CreatedAt, u.DisplayName
    ORDER BY t.CreatedAt DESC, t.Id DESC;
END;
GO

-- B2: a rolling month, not the previous calendar month.
CREATE OR ALTER PROCEDURE dbo.TopTicketCreators
    @AsOf datetime2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET @AsOf = COALESCE(@AsOf, SYSUTCDATETIME());

    SELECT TOP (5) u.Id, u.DisplayName, COUNT_BIG(*) AS TicketCount
    FROM dbo.Tickets AS t
    INNER JOIN dbo.Users AS u ON u.Id = t.CreatedBy
    WHERE t.CreatedAt >= DATEADD(month, -1, @AsOf) AND t.CreatedAt < @AsOf
    GROUP BY u.Id, u.DisplayName
    ORDER BY TicketCount DESC, u.Id ASC;
END;
GO

-- B3: a literal substring, case-insensitive and accent-sensitive in the exercise collation.
CREATE OR ALTER PROCEDURE dbo.SearchTickets
    @Query nvarchar(2000)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT t.Id, t.Title, t.Description, t.Status, t.Priority, t.CreatedAt
    FROM dbo.Tickets AS t
    WHERE NULLIF(@Query, N'') IS NOT NULL
      AND (CHARINDEX(@Query, t.Title) > 0 OR CHARINDEX(@Query, t.Description) > 0)
    ORDER BY t.CreatedAt DESC, t.Id DESC;
END;
GO

-- B4: strictly older than the threshold, excluding Closed.
CREATE OR ALTER PROCEDURE dbo.ListOverdueTickets
    @Days int,
    @AsOf datetime2(3) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @Days IS NULL OR @Days < 0
        THROW 51003, N'La antigüedad debe ser un número no negativo de días.', 1;
    SET @AsOf = COALESCE(@AsOf, SYSUTCDATETIME());
    DECLARE @Cutoff datetime2(3) = DATEADD(day, -@Days, @AsOf);

    SELECT t.Id, t.Title, t.Status, t.Priority, t.CreatedAt
    FROM dbo.Tickets AS t
    WHERE t.CreatedAt < @Cutoff AND t.Status <> N'Closed'
    ORDER BY t.CreatedAt ASC, t.Id ASC;
END;
GO
