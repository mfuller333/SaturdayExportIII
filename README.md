# Saturday Export III · The live SQL Server test

On December 23, 2026, SQL Server returned the same ten neighbors for exact and indexed search. The first lesson that met the evidence rule came fifth. The first four assumed a parallel path we had yet to prove.

[Full lab](https://github.com/mfuller333/SaturdayExportIII/tree/main) · [Successful run](https://github.com/mfuller333/SaturdayExportIII/actions/runs/51342300163) · [Workflow](.github/workflows/live-vector-check.yml) · [SQL guide](sql/README.md)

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

For the full lab, apply the one-line guard fix to main before release. Keep BatchTiming.sql as a separate optional exercise. This isolated test branch is not a replacement for the application branch.
