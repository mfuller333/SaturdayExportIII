-- Supplemental measurement for the disposable Part III test only.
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
-- Repeat both operations 1,000 times, including reset of the ten-row result table.
-- Excludes all model calls, initialization, plan capture and result rendering.
DECLARE @Exact TABLE (LessonId int PRIMARY KEY, D float NOT NULL);
DECLARE @Candidate TABLE (LessonId int PRIMARY KEY, D float NOT NULL);
DECLARE @Trials TABLE (PassNo int PRIMARY KEY, ExactUs bigint, CandidateUs bigint, Matches int);
DECLARE @Pass int=0, @Slot int, @i int, @Began datetime2(7), @E bigint, @A bigint;
WHILE @Pass <= 6
BEGIN
    SET @Slot = 0;
    WHILE @Slot < 2
    BEGIN
        SET @i = 0;
        IF (@Pass + @Slot) % 2 = 0
        BEGIN
            SET @Began = SYSUTCDATETIME();
            WHILE @i < 1000
            BEGIN
                DELETE FROM @Exact;
                INSERT @Exact (LessonId, D)
                SELECT TOP (10) l.LessonId, VECTOR_DISTANCE('cosine', l.Embedding, @Probe) AS D
                FROM dbo.SE3Lesson AS l
                ORDER BY D, l.LessonId;
                IF @@ROWCOUNT <> 10 THROW 51401, 'Exact count', 1;
                SET @i += 1;
            END;
            SET @E = DATEDIFF_BIG(microsecond, @Began, SYSUTCDATETIME());
        END
        ELSE
        BEGIN
            SET @Began = SYSUTCDATETIME();
            WHILE @i < 1000
            BEGIN
                DELETE FROM @Candidate;
                INSERT @Candidate (LessonId, D)
                SELECT TOP (10) l.LessonId, v.distance
                FROM VECTOR_SEARCH(
                    TABLE = dbo.SE3Lesson AS l, COLUMN = Embedding,
                    SIMILAR_TO = @Probe, METRIC = 'cosine', TOP_N = 10
                ) AS v
                ORDER BY v.distance;
                IF @@ROWCOUNT <> 10 THROW 51402, 'ANN count', 1;
                SET @i += 1;
            END;
            SET @A = DATEDIFF_BIG(microsecond, @Began, SYSUTCDATETIME());
        END;
        SET @Slot += 1;
    END;
    IF @Pass > 0
        INSERT @Trials
        SELECT @Pass,@E,@A,COUNT(*) FROM @Exact e JOIN @Candidate a ON a.LessonId=e.LessonId;
    SET @Pass += 1;
END;
SELECT * FROM @Trials ORDER BY PassNo;
IF EXISTS(SELECT 1 FROM @Trials WHERE ExactUs<=0 OR CandidateUs<=0)
    THROW 51403, 'Timing unresolved',1;
SELECT DISTINCT
    PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY ExactUs) OVER () / 1000.0 AS MedianExactUsPerCall,
    PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY CandidateUs) OVER () / 1000.0 AS MedianANNUsPerCall
FROM @Trials;
