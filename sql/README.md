# The Saturday clock in SQL Server 2025

For six C# agents, real local embeddings and saved reports, [open the full SQL Server 2025 lab](agents/README.md). Choose a temporary GitHub VM or keep your history on your own instance.

For the standalone T-SQL exercise, run [Timeline.sql](Timeline.sql) first. It works independently of the C# app, uses table variables and never contacts a model. In SSMS, select a test database and execute the entire file in a single batch. A failed assertion raises error 51000 or 51001.

## How much time can I explain?

The export starts at 05:00. The query waits on 142, which waits on 208. Count 05:10 to 05:28 once. A separate writer stalls on output from 05:26 to 05:40. The fixture establishes that the query is required and the lock costs 18 minutes. The missing dependency concerns only the writer. This is synthetic application telemetry.

The lab uses half-open intervals, with minutes counted from 05:00. A step ending at 05:28 and another starting at 05:28 share zero minutes. This fixture assumes that a comparable run has 54 minutes of required work and zero of these additional stalls.

| Case | Finish | Overlap | Known clock coverage | Delay explained | Still open |
| --- | --- | ---: | ---: | ---: | ---: |
| Shared progress gate | 06:24 | 2 | 30 | 30 | 0 |
| Independent branches | 06:12 | 2 | 30 | 18 | 0 |
| Writer dependency unknown | 06:24 | 2 | 30 | 18 | 12 |
| Writer stop missing | 06:24 | Unknown | 18 | 18 | 12 |
| Nested, shuffled waits | 06:24 | 4 | 30 | 30 | 0 |

- Shared gate. The query feeds the writer. The writer can still have buffered rows during the lock. Either stall freezes required progress in this simplified model. The stage takes 54 + 18 + 14 minus the two overlapping minutes, or 84 minutes.
- Independent branches. The writer reads a batch staged before 05:00 and closes the file at 05:52 (38 + 14). A separate query checks the batch against the load totals and passes at 06:12 (54 + 18). Release is the later finish. Without the stall the file closes at 05:38. Delivery stays at 06:12. FileClosedAt and TotalsVerifiedAt describe this case only. The SQL exercise models the timestamps with table variables. Compare FixLockOnly (06:08 shared, 05:54 independent) with FixWriterOnly (06:12 in both). Both columns stay NULL for the two incomplete cases. Required query work and blocking rule out release before 06:12. That lower bound alone cannot tell us what either fix would save.
- Unknown. The lock suspends required work. The writer's role in delivery is unverified. Thirty minutes of clock coverage alone cannot close the ticket.
- Gap. A missing end time stays unknown. SQL returns NULL for the overlap with the missing interval. The C# tally counts overlaps between complete intervals only, so its known overlap is zero.
- Nested. An extra two-minute writer pause falls entirely inside the lock. Splitting the longer stall into adjacent pieces changes no totals.

Try the edge fixture. A wait inside a longer wait ends early. Comparing the next start to only that short wait's end splits one continuous interval. The windowed `MAX` carries the furthest prior end forward. It also handles ties, duplicates and touching intervals. The test expects exactly `[0,14)` and `[80,84)` after clipping to the run.

For real traces, preserve the instance, run, request, task, dependency and timestamp precision. Compare like-for-like baselines on a common clock. A wait counter does not supply start and end times. A file stall does not, by itself, diagnose slow storage.

## Optional extension · Can a perfect search still suggest the wrong check?

Skip this extension to keep the lab entirely offline. These scripts are separate from the C# default. They use the SQL Server 2025 preview for vector indexes and approximate search. Check the installed build and index format before opting in.

1. Use a disposable, isolated SQL Server 2025 database named `SaturdayExportIII_Sandbox` with compatibility level 170. The DBA must already have enabled `PREVIEW_FEATURES` there. Use an account with access to the approved model and permission to create the two tables and index in this sandbox.
2. Verify an existing `EMBEDDINGS` external model called `SaturdayEmbed` that returns 768 dimensions. For a REST-backed model the DBA must have configured external REST access, permissions and endpoint security. Review the endpoint and billing before continuing. The lab never enables services, stores credentials or creates models. This is separate from the 1,024-dimensional agent lab. For Ollama, use a preconfigured HTTPS endpoint trusted by SQL Server. The agent lab's local HTTP address alone does not configure a SQL external model.
3. Read [VectorLab.sql](VectorLab.sql). It generates one question and 100 synthetic lesson texts. It sends them to the selected model for embedding, which may use the network and cost money. The engine or service can batch or retry. Change `@AllowSyntheticEmbeddings` to `1` only if approved. Run the whole batch once in autocommit mode. Only invented text belongs in this exercise.
4. Inspect the final index metadata. The script creates permanent tables `dbo.SE3Question` and `dbo.SE3Lesson`, then a cosine DiskANN index called `IX_SE3Cosine`. It refuses to overwrite existing objects. A failed setup can leave partial objects. Inspect the sandbox before retrying. Retire it under your usual disposable database policy after the lab.
5. On an earlier-format SQL Server 2025 index, execute [Compare.sql](Compare.sql). It reuses the saved probe. Include the actual execution plan once to check for an approximate vector index operator and inspect warnings. If SQL Server falls back to an exact scan, label it a scan. Turn plan collection off for the timing runs.
6. The script alternates query order for six measured pairs after warming both queries once. It reports elapsed microseconds including the insert of ten IDs and distances into a table variable. These single-machine timings can include timer noise and do not include embedding or network time. Record the build, index version, plan and run conditions. A 100-row table teaches the mechanics. It cannot establish a speed advantage at production size.
7. If the timer reports zero, use [BatchTiming.sql](BatchTiming.sql) on the same sandbox with actual plan collection off. It warms up both searches, then alternates their order over six pairs of 1,000 searches each. Every lookup must return ten rows. The script reports each batch in microseconds and divides the median batch duration by 1,000 to estimate time per lookup, including the result table reset and insert. It reuses the same question and makes no model calls.

### Read the results

`VECTOR_DISTANCE('cosine', ...)` sorts smallest distance first. The reference query breaks ties by lesson ID. Recall@10 counts IDs that appear in both sets and divides by ten. A tie at the boundary can change strict ID recall. The final output joins the two sets for inspection. Even a perfect recall score says nothing about the correct fix. The fixture withholds the writer dependency, so only the request for more evidence passes its policy check.

### Which vector index did I get?

SQL Server 2025 uses the earlier preview syntax on builds with the older index format. Its searchable table needs a clustered integer primary key. Load at least 100 non-null vectors before creating the index. Earlier indexes normally make the table read-only and apply filters after retrieval. The corpus contains only reviewed lessons and the probe is stored separately. There is no eligibility filter hidden in the search.

The newer format documented for supported Azure SQL and Fabric offerings uses a different query shape. If your index metadata shows version 3 or later, replace the candidate SELECT in Compare.sql with the corresponding form below, retaining the INSERT. Check your target's current documentation. Combining the two forms can raise error 42274.

```sql
SELECT TOP (10) WITH APPROXIMATE l.LessonId, v.distance
FROM VECTOR_SEARCH(
    TABLE = dbo.SE3Lesson AS l,
    COLUMN = Embedding,
    SIMILAR_TO = @Probe,
    METRIC = 'cosine'
) AS v
ORDER BY v.distance;
```

### Microsoft references

- [Vector search and vector indexes](https://learn.microsoft.com/en-us/sql/sql-server/ai/vectors?view=sql-server-ver17)
- [CREATE EXTERNAL MODEL](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-external-model-transact-sql?view=sql-server-ver17) and [AI_GENERATE_EMBEDDINGS](https://learn.microsoft.com/en-us/sql/t-sql/functions/ai-generate-embeddings-transact-sql?view=sql-server-ver17)
- [CREATE VECTOR INDEX and index version checks](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-vector-index-transact-sql?view=sql-server-ver17)
- [VECTOR_SEARCH and version-specific syntax](https://learn.microsoft.com/en-us/sql/t-sql/functions/vector-search-transact-sql?view=sql-server-ver17)
- [VECTOR_DISTANCE](https://learn.microsoft.com/en-us/sql/t-sql/functions/vector-distance-transact-sql?view=sql-server-ver17)
