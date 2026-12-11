:ON ERROR EXIT
IF DB_NAME() <> N'TecnovaSqlExercise'
    THROW 51000, N'Este script solo se ejecuta en TecnovaSqlExercise.', 1;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.Users
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Email nvarchar(254) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    DisplayName nvarchar(120) NOT NULL
);

CREATE TABLE dbo.Tickets
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
    Title nvarchar(120) NOT NULL,
    Description nvarchar(2000) NOT NULL,
    Priority nvarchar(8) NOT NULL,
    Status nvarchar(10) NOT NULL,
    CreatedAt datetime2(3) NOT NULL,
    UpdatedAt datetime2(3) NOT NULL,
    CreatedBy int NOT NULL,
    CONSTRAINT FK_Tickets_Users FOREIGN KEY (CreatedBy) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_Tickets_Title CHECK (LEN(LTRIM(RTRIM(Title))) >= 5),
    CONSTRAINT CK_Tickets_Description CHECK (LEN(LTRIM(RTRIM(Description))) >= 10),
    CONSTRAINT CK_Tickets_Priority CHECK (Priority COLLATE Latin1_General_100_BIN2 IN (N'Low', N'Medium', N'High', N'Critical')),
    CONSTRAINT CK_Tickets_Status CHECK (Status COLLATE Latin1_General_100_BIN2 IN (N'Open', N'InProgress', N'Resolved', N'Closed')),
    CONSTRAINT CK_Tickets_Timestamps CHECK (UpdatedAt >= CreatedAt)
);

CREATE TABLE dbo.Comments
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Comments PRIMARY KEY,
    TicketId int NOT NULL,
    [Text] nvarchar(1000) NOT NULL,
    CreatedAt datetime2(3) NOT NULL,
    CreatedBy int NOT NULL,
    CONSTRAINT FK_Comments_Tickets FOREIGN KEY (TicketId) REFERENCES dbo.Tickets (Id),
    CONSTRAINT FK_Comments_Users FOREIGN KEY (CreatedBy) REFERENCES dbo.Users (Id),
    CONSTRAINT CK_Comments_Text CHECK (LEN(LTRIM(RTRIM([Text]))) >= 2)
);

COMMIT TRANSACTION;
