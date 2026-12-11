:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE INDEX IX_Tickets_Status_Priority_CreatedAt_Id
    ON dbo.Tickets (Status, Priority, CreatedAt DESC, Id DESC)
    INCLUDE (Title, CreatedBy);

CREATE INDEX IX_Comments_TicketId
    ON dbo.Comments (TicketId);

COMMIT TRANSACTION;
GO
