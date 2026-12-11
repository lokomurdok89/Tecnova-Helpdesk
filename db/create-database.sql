:ON ERROR EXIT
IF DB_NAME() <> N'master'
    THROW 51000, N'Conéctate a master en la instancia dedicada al ejercicio.', 1;
IF DB_ID(N'TecnovaSqlExercise') IS NOT NULL
    THROW 51001, N'TecnovaSqlExercise ya existe; no se sobrescribirá.', 1;
GO

CREATE DATABASE TecnovaSqlExercise COLLATE Latin1_General_100_CI_AS_SC;
GO
