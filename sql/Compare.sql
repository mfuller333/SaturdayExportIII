-- SQL Server 2025 preview, earlier vector index format (TOP_N).
-- Run after VectorLab.sql. Reuses the stored query. No new embedding calls.
-- Include actual execution plans to verify the path before reporting ANN timings.
SET NOCOUNT ON;
IF DB_NAME() <> N'SaturdayExportIII_Sandbox'
    THROW 51200, 'Select the disposable SaturdayExportIII_Sandbox first.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.vector_indexes
               WHERE object_id = OBJECT_ID(N'dbo.SE3Lesson') AND name = N'IX_SE3Cosine'
                 AND distance_metric = 'cosine')
    THROW 51201, 'The expected cosine index is missing. Avoid timing a fallback scan.', 1;

DECLARE @Probe vector(768);
SELECT @Probe = Embedding FROM dbo.SE3Question WHERE QuestionId = 1;
IF @Probe IS NULL OR (SELECT COUNT(*) FROM dbo.SE3Lesson) <> 100
    THROW 51202, 'The seed run is incomplete.', 1;

-- Baseline and candidate return IDs and distances only. No post-filter.
-- At each pass, alternate which query runs first. Pass 0 warms both plans.
DECLARE @Exact TABLE (LessonId int PRIMARY KEY, D float NOT NULL);
DECLARE @Candidate TABLE (LessonId int PRIMARY KEY, D float NOT NULL);
DECLARE @Trials TABLE (
    PassNo int PRIMARY KEY, ExactUs bigint, CandidateUs bigint,
    Returned int, Matches int, RecallAt10 decimal(4,3)
);
DECLARE @Pass int = 0, @Slot int, @Began datetime2(7), @E bigint, @A bigint;
WHILE @Pass <= 6
BEGIN
    DELETE FROM @Exact;
    DELETE FROM @Candidate;
    SET @Slot = 0;
    WHILE @Slot < 2
    BEGIN
        IF (@Pass + @Slot) % 2 = 0
        BEGIN
            SET @Began = SYSUTCDATETIME();
            INSERT @Exact (LessonId, D)
            SELECT TOP (10) l.LessonId, VECTOR_DISTANCE('cosine', l.Embedding, @Probe) AS D
            FROM dbo.SE3Lesson AS l
            ORDER BY D, l.LessonId;
            SET @E = DATEDIFF_BIG(microsecond, @Began, SYSUTCDATETIME());
        END
        ELSE
        BEGIN
            SET @Began = SYSUTCDATETIME();
            INSERT @Candidate (LessonId, D)
            SELECT TOP (10) l.LessonId, v.distance
            FROM VECTOR_SEARCH(
                TABLE = dbo.SE3Lesson AS l, COLUMN = Embedding,
                SIMILAR_TO = @Probe, METRIC = 'cosine', TOP_N = 10
            ) AS v
            ORDER BY v.distance;
            SET @A = DATEDIFF_BIG(microsecond, @Began, SYSUTCDATETIME());
        END;
        SET @Slot += 1;
    END;

    IF (SELECT COUNT(*) FROM @Exact) <> 10
        THROW 51203, 'Cannot calculate recall without ten exact neighbors.', 1;
    IF @Pass > 0
        INSERT @Trials
        SELECT @Pass, @E, @A, COUNT(*), COUNT(e.LessonId), COUNT(e.LessonId) / 10.0
        FROM @Candidate AS a LEFT JOIN @Exact AS e ON a.LessonId = e.LessonId;
    SET @Pass += 1;
END;
SELECT * FROM @Trials ORDER BY PassNo;

-- Last pass. Keep distance and lesson applicability separate.
-- This question deliberately withholds the dependency evidence. The only
-- approved action for this fixture is to ask for the missing trace.
SELECT l.LessonId, l.Topic, e.D AS ExactDistance, a.D AS CandidateDistance,
       CASE WHEN l.Topic = 'unknown' THEN 'Ask for trace' ELSE 'Does not qualify' END AS EvidenceCheck,
       l.Advice
FROM @Exact AS e FULL OUTER JOIN @Candidate AS a ON a.LessonId = e.LessonId
JOIN dbo.SE3Lesson AS l ON l.LessonId = COALESCE(e.LessonId, a.LessonId)
ORDER BY COALESCE(e.D, a.D), l.LessonId;
