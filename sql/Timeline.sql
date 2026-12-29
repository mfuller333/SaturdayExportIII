-- Saturday Export III | Minutes since 05:00 on one synthetic clock.
-- Run the whole batch. Table variables only. No model, endpoint or preview feature.
SET NOCOUNT ON;

DECLARE @Start datetime2(0) = '2026-12-19T05:00:00';
DECLARE @QueryWork int = 54, @WriterWork int = 38;
DECLARE @Runs TABLE (
    RunId int PRIMARY KEY,
    Scenario varchar(16) NOT NULL,
    FinishMin int NOT NULL,
    Dependency varchar(16) NOT NULL
);
INSERT @Runs VALUES
    (1, 'shared',   84, 'shared'),
    (2, 'parallel', 72, 'independent'),
    (3, 'unknown',  84, 'unverified'),
    (4, 'gap',      84, 'unverified'),
    (5, 'nested',   84, 'shared'),
    (6, 'edge tests', 84, 'test');

DECLARE @Waits TABLE (
    RunId int NOT NULL,
    SampleId int NOT NULL,
    Branch varchar(8) NOT NULL,
    StartMin int NULL,
    EndMin int NULL,
    PRIMARY KEY (RunId, SampleId)
);
-- The query waited for 142 while 142 waited for 208. This is ONE query interval.
-- Every case has a verified query delay. Only the writer dependency varies.
-- Shared: the query feeds the writer. Either stall stops the delivery clock.
-- Independent: the writer reads an already staged batch. A separate query
-- checks its totals. Release requires both a closed file and a passing check.
INSERT @Waits
SELECT RunId, 1, 'query', 10, 28 FROM @Runs WHERE RunId <= 5
UNION ALL
SELECT RunId, 2, 'writer', 26, CASE WHEN RunId <> 4 THEN 40 END
FROM @Runs WHERE RunId <= 4;

INSERT @Waits VALUES
    (5, 2, 'writer', 30, 40), (5, 3, 'writer', 14, 16), (5, 4, 'writer', 26, 30);

-- An island beginning at -4 contains [2,3). Looking only at LAG(EndMin)
-- would incorrectly start a new island at 8. Also test clipping on both sides.
INSERT @Waits VALUES
    (6, 1, 'writer', 80, 90), (6, 2, 'query', -4, 10),
    (6, 3, 'query', 2, 3),    (6, 4, 'writer', 8, 12),
    (6, 5, 'writer', 12, 14), (6, 6, 'query', -4, 10),
    (6, 7, 'writer', 23, 23), (6, 8, 'query', 84, 90),
    (6, 9, 'writer', 19, 18), (6,10, 'query', NULL, 32);

-- Keep raw observations for audit. Reject missing or reversed endpoints.
-- Clip half-open intervals to [0,FinishMin) and omit empty intersections.
DECLARE @Islands TABLE (
    RunId int, Lane varchar(8), FirstMin int, LastMin int,
    PRIMARY KEY (RunId, Lane, FirstMin)
);
;WITH Clipped AS (
    SELECT w.RunId, w.SampleId, w.Branch,
           GREATEST(0, w.StartMin) AS A, LEAST(r.FinishMin, w.EndMin) AS B
    FROM @Waits AS w JOIN @Runs AS r ON r.RunId = w.RunId
    WHERE w.StartMin IS NOT NULL AND w.EndMin IS NOT NULL AND w.StartMin < w.EndMin
), Edges AS (
    -- One pass for the common clock and one per branch.
    SELECT c.*, x.Lane,
           MAX(B) OVER (PARTITION BY RunId, x.Lane
                        ORDER BY A, B, SampleId
                        ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING) AS PriorEnd
    FROM Clipped AS c
    CROSS APPLY (VALUES ('clock'), (c.Branch)) AS x(Lane)
    WHERE A < B
), Numbered AS (
    -- Adjacent intervals touch and can share an island without sharing a minute.
    SELECT *,
           SUM(CASE WHEN PriorEnd IS NULL OR A > PriorEnd THEN 1 ELSE 0 END)
             OVER (PARTITION BY RunId, Lane
                   ORDER BY A, B, SampleId ROWS UNBOUNDED PRECEDING) AS Island
    FROM Edges
)
INSERT @Islands
SELECT RunId, Lane, MIN(A), MAX(B) FROM Numbered
GROUP BY RunId, Lane, Island;

-- Additional assumptions for these five fixtures only:
-- query stalls always suspend required work. Writer stalls suspend the shared
-- gate or a separate branch, depending on the independently verified dependency.
-- The baseline excludes these extra waits. A missing stop is never set to 06:24.
DECLARE @Report TABLE (
    RunId int PRIMARY KEY,
    QueryMin int, WriterMin int NULL, CoveredMin int, ExplainedMin int, OpenMin int
);
;WITH Times AS (
    SELECT r.RunId, r.Dependency, r.FinishMin,
           SUM(CASE WHEN Lane = 'query'  THEN LastMin - FirstMin END) AS Q,
           SUM(CASE WHEN Lane = 'writer' THEN LastMin - FirstMin END) AS W,
           SUM(CASE WHEN Lane = 'clock'  THEN LastMin - FirstMin END) AS Covered
    FROM @Runs AS r LEFT JOIN @Islands AS i ON r.RunId = i.RunId
    WHERE r.Dependency <> 'test'
    GROUP BY r.RunId, r.Dependency, r.FinishMin
), Replay AS (
    SELECT *, CASE Dependency
        WHEN 'shared' THEN Covered
        WHEN 'independent' THEN GREATEST(@QueryWork + Q, @WriterWork + W) - @QueryWork
        WHEN 'unverified' THEN Q
    END AS Explained
    FROM Times
)
INSERT @Report
SELECT RunId, Q, W, Covered, Explained, FinishMin - @QueryWork - Explained FROM Replay;

IF (SELECT COUNT(*) FROM @Report) <> 5 OR EXISTS (
    SELECT * FROM (VALUES (1,18,14,30,30,0), (2,18,14,30,18,0),
                          (3,18,14,30,18,12), (4,18,NULL,18,18,12), (5,18,16,30,30,0))
        AS Expected(RunId, Q, W, Covered, Explained, Unexplained)
    EXCEPT
    SELECT RunId, QueryMin, WriterMin, CoveredMin, ExplainedMin, OpenMin FROM @Report
)
    THROW 51000, 'Delay accounting failed. Check branch dependencies or interval coverage.', 1;

IF (SELECT COUNT(*) FROM @Islands WHERE RunId = 6 AND Lane = 'clock') <> 2
   OR NOT EXISTS (SELECT 1 FROM @Islands WHERE RunId = 6 AND Lane = 'clock'
                  AND FirstMin = 0 AND LastMin = 14)
   OR NOT EXISTS (SELECT 1 FROM @Islands WHERE RunId = 6 AND Lane = 'clock'
                  AND FirstMin = 80 AND LastMin = 84)
    THROW 51001, 'Nested, duplicate, adjacent, clipped or invalid intervals failed.', 1;

SELECT r.Scenario, DATEADD(minute, r.FinishMin, @Start) AS FinishedAt,
       r.FinishMin - @QueryWork AS ExtraRuntimeMin,
       t.QueryMin, t.WriterMin, t.QueryMin + t.WriterMin - t.CoveredMin AS OverlapMin,
       t.CoveredMin, t.ExplainedMin, t.OpenMin,
       CASE WHEN r.Dependency = 'independent'
            THEN DATEADD(minute, @WriterWork + t.WriterMin, @Start) END AS FileClosedAt,
       CASE WHEN r.Dependency = 'independent'
            THEN DATEADD(minute, @QueryWork + t.QueryMin, @Start) END AS TotalsVerifiedAt,
       -- In these complete fixtures the remaining stalls occur before the
       -- work would finish. Keep their timestamps fixed when removing one.
       DATEADD(minute, CASE r.Dependency
           WHEN 'shared' THEN @QueryWork + t.WriterMin
           WHEN 'independent' THEN GREATEST(@QueryWork, @WriterWork + t.WriterMin)
       END, @Start) AS FixLockOnly,
       DATEADD(minute, CASE r.Dependency
           WHEN 'shared' THEN @QueryWork + t.QueryMin
           WHEN 'independent' THEN GREATEST(@QueryWork + t.QueryMin, @WriterWork)
       END, @Start) AS FixWriterOnly
FROM @Report AS t JOIN @Runs AS r ON r.RunId = t.RunId ORDER BY r.RunId;

SELECT RunId, Lane, FirstMin, LastMin, LastMin - FirstMin AS Minutes
FROM @Islands ORDER BY RunId, Lane, FirstMin;
