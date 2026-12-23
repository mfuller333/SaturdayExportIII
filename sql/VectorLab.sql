-- Optional preview exercise. Read README.md first. Run this file as ONE batch.
-- The preconfigured model can send text off the server and incur charges.
-- Creates two persistent lab tables and a vector index. Never run in production.
SET NOCOUNT ON;

DECLARE @AllowSyntheticEmbeddings bit = 0;
IF @AllowSyntheticEmbeddings <> 1 OR @AllowSyntheticEmbeddings IS NULL
    THROW 51100, 'Stopped by default. Review sql/README.md before opting in.', 1;
IF DB_NAME() <> N'SaturdayExportIII_Sandbox' OR @@TRANCOUNT <> 0
    THROW 51101, 'Use the isolated SaturdayExportIII_Sandbox in autocommit mode.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.database_scoped_configurations
               WHERE name = N'PREVIEW_FEATURES' AND CONVERT(nvarchar(30), value) IN (N'1', N'ON'))
    THROW 51102, 'The DBA must already have enabled preview features on this sandbox.', 1;
IF OBJECT_ID(N'dbo.SE3Lesson') IS NOT NULL OR OBJECT_ID(N'dbo.SE3Question') IS NOT NULL
    THROW 51103, 'Lab objects already exist. Reuse a completed lab with Compare.sql.', 1;

-- 5 x 5 x 4 = 100 reviewed, invented scenarios. This seed set lives in the
-- script so there is no query over production data for the model to process.
DECLARE @Seeds TABLE (
    LessonId int PRIMARY KEY,
    Topic varchar(12) NOT NULL,
    Advice nvarchar(500) NOT NULL
);
INSERT @Seeds
SELECT (t.N - 1) * 20 + (w.N - 1) * 4 + c.N, t.Topic,
       CONCAT(w.Workload, N' ', c.ContextText, N' ', t.Advice)
FROM (VALUES
    (1, 'gate',    N'Count the union of overlapping waits only after verifying a shared progress gate.'),
    (2, 'branch',  N'Check both parallel finish times. A writer that finishes early can absorb a stall.'),
    (3, 'unknown', N'Writer dependency missing. Capture stage timestamps before assigning extra minutes.'),
    (4, 'plan',    N'When the plan changes and reads jump, compare the load and statistics order on a copy.'),
    (5, 'start',   N'If the job started late, compare the scheduled and actual starts before blaming runtime.')
) AS t(N, Topic, Advice)
CROSS JOIN (VALUES
    (1, N'Saturday export.'), (2, N'Nightly report.'), (3, N'Invoice archive.'),
    (4, N'Catalog feed.'), (5, N'Monthly extract.')
) AS w(N, Workload)
CROSS JOIN (VALUES
    (1, N'First attempt.'), (2, N'After maintenance.'),
    (3, N'During catch-up.'), (4, N'After a retry.')
) AS c(N, ContextText);

-- The deployment named SaturdayEmbed must produce 768 floats per string.
-- Generate exactly one question vector and keep it out of the searchable corpus.
DECLARE @Question nvarchar(500) =
  N'Saturday export. Query blocked for eighteen minutes and writer stalled for fourteen. Did both stop the same downstream stage?';
DECLARE @Probe vector(768) = AI_GENERATE_EMBEDDINGS(@Question USE MODEL SaturdayEmbed);
IF @Probe IS NULL
    THROW 51104, 'Embedding provider returned no query vector.', 1;

CREATE TABLE dbo.SE3Question (
    QuestionId int PRIMARY KEY CHECK (QuestionId = 1),
    QuestionText nvarchar(500) NOT NULL,
    Embedding vector(768) NOT NULL
);
CREATE TABLE dbo.SE3Lesson (
    LessonId int PRIMARY KEY CLUSTERED,
    Topic varchar(12) NOT NULL,
    Advice nvarchar(500) NOT NULL,
    Embedding vector(768) NOT NULL
);
INSERT dbo.SE3Question (QuestionId, QuestionText, Embedding)
VALUES (1, @Question, @Probe);
INSERT dbo.SE3Lesson (LessonId, Topic, Advice, Embedding)
SELECT LessonId, Topic, Advice, AI_GENERATE_EMBEDDINGS(Advice USE MODEL SaturdayEmbed)
FROM @Seeds;

IF (SELECT COUNT(*) FROM dbo.SE3Lesson) <> 100
    THROW 51105, 'The seed set is incomplete. Stop before building the index.', 1;

-- Build after loading. Earlier vector index formats make the base table read-only.
CREATE VECTOR INDEX IX_SE3Cosine ON dbo.SE3Lesson(Embedding)
WITH (METRIC = 'cosine', TYPE = 'DiskANN');

SELECT name, vector_index_type, distance_metric, build_parameters
FROM sys.vector_indexes WHERE object_id = OBJECT_ID(N'dbo.SE3Lesson');
