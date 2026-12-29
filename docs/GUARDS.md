# Three ways to keep a convincing answer out of trouble

Start at the repository root with the .NET 10 SDK. These exercises use invented evidence and need no server, model account or credentials.

```console
dotnet build -c Release
dotnet run -c Release --no-build -- test
```

## Give the assistant a memory with a very small vocabulary

The [Institutional Memory agent](../Engine.cs) reads one approved check. Merge overlapping waits once, then establish which task held up delivery. If you can’t establish that dependency, an exact sum is still a guess.

The in-process read and the [local MCP server](../Memory.cs) use the same fixed catalog. It contains three synthetic revision-one checks. The tool accepts an optional topic of `overlap`, `identity` or `regression`. Omit the topic to get the same advice as the agent. This is a controlled lookup. It has no network client, database handle, history reader or approval method.

Run the following command after the Release build. The server waits for one JSON message per line on standard input. It writes JSON responses only to standard output.

```console
dotnet bin/Release/net10.0/SaturdayExportIII.dll mcp
```

Send the first line, confirm protocol version `2025-06-18` and then send the remaining lines separately.

```jsonl
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"case-reader","version":"1"}}}
{"jsonrpc":"2.0","method":"notifications/initialized"}
{"jsonrpc":"2.0","id":2,"method":"tools/list"}
{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"search_reviewed_lessons","arguments":{"topic":"overlap"}}}
```

Expect three replies. The notification gets none. The last reply includes the advice in `result.structuredContent.advice`. The ordinary text content carries the same data. Try an unlisted topic or an extra argument and expect error code `-32602`. End the input stream to stop. Messages are limited to 16 KiB and 16 levels of JSON. This teaching implementation supports a [single MCP handshake version](https://modelcontextprotocol.io/specification/2025-06-18/basic/lifecycle) and [one tool](https://modelcontextprotocol.io/specification/2025-06-18/server/tools).

## Give 208 the benefit of the doubt

```console
dotnet run -c Release --no-build -- review
```

[Review.cs](../Review.cs) replays four refusals. The same session number can belong to a different login. The transaction can change. Usage can hit our escalation threshold. A correct screenshot can become old enough to vote.

The final prompt shows the original synthetic instance, session, login, transaction and log usage. Type `APPROVE` within 30 seconds in an interactive terminal to display a metadata query. Press Enter to skip. Piped input cannot grant approval. The example simulates the fresh sample and checks the elapsed time after input. If the proposal has expired, run the exercise again. The login time in the example assumes the fictitious SQL instance runs on UTC.

The lab escalates missing or invalid usage and usage at or above 1,024 MiB. Those are illustrative policy choices. Log usage alone cannot predict rollback time. Approval permits only a preview. The process has no SQL connection and sends no commands. A production capture would need fresh authoritative observations, scoped permissions and an audited operator identity.

Only the final review writes one JSON line per invocation to `SaturdayExportIII/review.jsonl` under the current user’s local application data folder. The command prints the path. The record contains a dry-run decision, timestamps and synthetic fields. It never stores typed text or changes the approved lessons. This disposable local file provides no tamper protection. Delete it to reset the exercise. Tests use memory streams.

## Give Case 10 a permanent job

The [four later pairs from Part II](https://github.com/mfuller333/SaturdayExportII/blob/HEAD/cuda/Calibration.cs) now serve as regression fixtures. Both candidates in each pair already passed the evidence check. Each score blends question similarity and the earlier verified replay rate. The weight is the share given to replay history. Ties favor A.

```console
dotnet run -c Release --no-build -- regression
```

| Case | Similarity alone | 30% history | Reviewed choice |
| --- | --- | --- | --- |
| 07 | A | B | B |
| 08 | A | A | A |
| 09 | B | A | A |
| 10 | A | B | A |

Case 10 gives A a similarity of 0.92 and history of 0.65. B has 0.86 and 0.95. At 30% history, A scores 0.839 and B scores 0.887. B wins. The reviewer picked A.

The aggregate improves from two to three correct. Someone still has to tell the DBA who owned Case 10. The [gate](../Regression.cs) protects every previously correct row, currently 08 and 10. The demonstration succeeds only when it sees the expected rejection.

Use the next command to check a candidate directly. A weight of 0.15 preserves both protected rows. That result alone does not establish a best weight.

```console
dotnet run -c Release --no-build -- gate 0.15
```

The next command intentionally fails with a nonzero exit status. This is the behavior to require for a regressing candidate in CI.

```console
dotnet run -c Release --no-build -- gate 0.30
```

In a real release, pass the candidate actually being shipped and compare it against the current approved baseline. Keep a separate untouched evaluation set. Four familiar examples cannot tell you how well the next hundred incidents will go.
