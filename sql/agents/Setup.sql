-- Dedicated synthetic lab database. This script does not modify instance settings.
SET XACT_ABORT ON;
IF DB_NAME() <> N'SaturdayExportIII' OR CONVERT(int,SERVERPROPERTY('ProductMajorVersion')) <> 17
    THROW 51100, 'Use the dedicated SaturdayExportIII lab database on SQL Server 2025.',1;

IF OBJECT_ID('iii.Evidence','U') IS NOT NULL AND COL_LENGTH(N'iii.Evidence',N'Embedding') IS NULL
    THROW 51101, 'Initialize a fresh lab for the 1,024-dimensional embedding schema.',1;

BEGIN TRAN;
IF SCHEMA_ID('iii') IS NULL EXEC('CREATE SCHEMA iii AUTHORIZATION dbo');

IF OBJECT_ID('iii.Evidence','U') IS NULL
    CREATE TABLE iii.Evidence (
        EvidenceId bigint IDENTITY PRIMARY KEY,
        Scenario varchar(16) NOT NULL,
        SnapshotJson nvarchar(max) NOT NULL CHECK (ISJSON(SnapshotJson,OBJECT)=1),
        Features vector(6) NOT NULL,
        EmbeddingModel varchar(64) NOT NULL,
        Embedding vector(1024) NOT NULL,
        SavedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME()
    );

IF OBJECT_ID('iii.Lesson','U') IS NULL
    CREATE TABLE iii.Lesson (
        LessonId bigint IDENTITY PRIMARY KEY,
        EvidenceId bigint NOT NULL REFERENCES iii.Evidence(EvidenceId),
        Advice nvarchar(1000) NOT NULL,
        EmbeddingModel varchar(64) NOT NULL,
        Embedding vector(1024) NOT NULL,
        ProposedBy sysname NOT NULL DEFAULT ORIGINAL_LOGIN(),
        ProposedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
        ReviewState varchar(12) NOT NULL DEFAULT 'pending'
            CHECK (ReviewState IN ('pending','approved','retired')),
        ApprovedBy sysname NULL, ApprovedAt datetime2(3) NULL,
        RetiredBy sysname NULL, RetiredAt datetime2(3) NULL
    );

IF OBJECT_ID('iii.Investigation','U') IS NULL
    CREATE TABLE iii.Investigation (
        RunId bigint IDENTITY PRIMARY KEY,
        EvidenceId bigint NOT NULL REFERENCES iii.Evidence(EvidenceId),
        LessonId bigint NULL REFERENCES iii.Lesson(LessonId),
        Similarity float NULL,
        EvidenceSimilarity float NULL,
        WriterImpact int NULL,
        Unexplained int NOT NULL,
        ReportJson nvarchar(max) NOT NULL CHECK (ISJSON(ReportJson,OBJECT)=1),
        SavedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
        CHECK ((LessonId IS NULL AND Similarity IS NULL AND EvidenceSimilarity IS NULL) OR (LessonId IS NOT NULL AND Similarity IS NOT NULL AND EvidenceSimilarity IS NOT NULL))
    );
COMMIT;
