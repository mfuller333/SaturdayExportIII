# Saturday Export III · The live SQL Server test

On December 23, 2026, SQL Server returned the same ten neighbors for exact and indexed search. The first lesson that met the evidence rule came fifth. The first four assumed a parallel path we had yet to prove.

[Full lab](https://github.com/mfuller333/SaturdayExportIII/tree/main) · [Successful run](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51342300163) · [Workflow](https://github.com/mfuller333/SaturdayExportIII/blob/36263251cf8dca303e82f4af3554a40cedbcf8f2/.github/workflows/live-vector-check.yml) · [SQL guide](sql/README.md)

## What actually ran

This branch isolates a disposable test. The application is on main. The SQL fixtures came from [f22484b](https://github.com/mfuller333/SaturdayExportIII/tree/f22484ba6b8e1424f77160d89e84232c64be34b4/sql). Only the preview guard in [VectorLab.sql](sql/VectorLab.sql) changed. The [initial test](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51340916260) found error 245 converting an unrelated OFF setting to an integer. The corrected check accepts 1 or ON as text. The [rerun](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51341591922) confirmed the check rejects preview OFF with error 51102 and permits ON. Explicit opt-in remains off in the distributed script.

The final run used SQL Server 2025 Enterprise Developer 17.0.5075.4 (CU11-GDR), Linux x64, database compatibility 170. The disposable database ran on an internal Docker network. SQL Server called a local Ollama nomic-embed-text:v1.5 model (0a109f422b47) over HTTPS. No customer data or paid inference service was involved.

- [Timeline.sql](sql/Timeline.sql) passed all five scenarios and the clipping, touching, nested and invalid interval checks.
- AI_GENERATE_EMBEDDINGS generated 768-dimensional embeddings for 100 invented lessons and a separate question. All 100 self-distances were zero.
- The actual plan showed a Vector Index Seek on IX_SE3Cosine (DiskANN, cosine) returning ten rows.
- [Compare.sql](sql/Compare.sql) returned ten IDs matching the ten exact neighbors in each of six measurements on the same question. The top four IDs were 24, 21, 23 and 22. Lesson 41 was the first that asked for the missing dependency trace.

## How long did it take?

Single calls read as zero on this timer. [BatchTiming.sql](sql/BatchTiming.sql) ran one warm-up pair and six measured pairs of 1,000 executions per method, alternating the order. Each execution cleared a ten-row table variable, inserted the results and verified the count. The following values are elapsed milliseconds per batch, with the overlap in the two result sets checked at the end of each pair.

| Pair | Exact (ms) | DiskANN (ms) | Shared IDs |
| ---: | ---: | ---: | ---: |
| 1 | 269.073 | 1,120.852 | 10 |
| 2 | 257.435 | 1,128.346 | 10 |
| 3 | 242.515 | 1,103.436 | 10 |
| 4 | 257.010 | 1,115.216 | 10 |
| 5 | 257.507 | 1,128.843 | 10 |
| 6 | 241.764 | 1,128.563 | 10 |

The median batch divided by 1,000 gives 0.257 ms for exact search and 1.125 ms for indexed search per lookup. These timings exclude model work, index construction, plan capture and network time. One repeated probe on 100 rows cannot establish recall or speed for other questions or a larger database.

## Verification from fresh downloads

The [SQL fix and optional batch timer](https://github.com/mfuller333/SaturdayExportIII/commit/ce52a7b4ae34cf0a8f42fe4add90a2eb7e027f42) landed on main at `ce52a7b`. The [regular checks and Windows packaging](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51344322316) passed.

- [Windows](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51344847249/job/158625143608) and [Linux](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51344847249/job/158625142722) each downloaded a fresh source ZIP, verified all 44 files against that commit and built Release with zero warnings. Each ran 37 engine checks including 500 generated interval sets, the five case replays, the approval and budget checks, the MCP transcript and 400 loopback HTTP requests across four concurrency levels. All 95 relative Markdown file links resolved. Windows also downloaded the self-contained package, verified its digest and ran the packaged executable.
- The Linux job ran the SQL scripts from that ZIP. The preview guard passed with preview off and on. SQL Server generated 101 embeddings, executed a Vector Index Seek and matched all ten exact neighbors on all six measurements of the same question. The fresh medians were 0.204 ms per exact lookup and 0.989 ms per indexed lookup on this small sample.
- The first Linux job shows a failure in the browser test. The harness compared a CSS-capitalized label with mixed-case text. The [first retry](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51345743470) tried to reset a case before its verdict revealed the button. The corrected harness reads the underlying label, checks Resume and Replay separately and uses Reset after the verdict. No application changes were necessary.
- The [final Chrome run](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51346094347) verified a new download against the same commit. All 20 cases passed across recorded and live C# modes at 390 and 1366 pixels. The tests exercised the keyboard, reduced motion, replay, answers, six-agent reports, trace expansion, layout and case navigation. The server refused a cross-site request and interactive approval showed only the read-only metadata preview.
