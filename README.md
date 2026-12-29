# Saturday Export III · Where Did Those 12 Minutes Go?

**[Play the live demo →](https://mfuller333.github.io/SaturdayExportIII/)** · **[Read Part III](https://sqlinsider.com/2026/12/29/saturday-export-%c2%b7-part-iii-where-did-those-12-minutes-go/)** · [GitHub walkthrough](lab/README.md) · [Download the lab](https://github.com/mfuller333/SaturdayExportIII/archive/HEAD.zip) · [C# demo](#run-it-locally) · [Full SQL lab](sql/agents/README.md) · [MCP and review](docs/GUARDS.md) · [Article on GitHub](ARTICLE.md) · [SQL Server Insider](https://sqlinsider.com/)

[![A raccoon steals a glowing slice of the clock as a detective and a robot give chase](docs/heist.jpg)](https://mfuller333.github.io/SaturdayExportIII/)

I sent five agents looking for 30 missing minutes. They found 18. I hired a sixth to find the other 12.

It came back with 14.

Apparently, I’ve taught my AI how to bill overtime.

[Part II](https://github.com/mfuller333/SaturdayExportII) traced the lock to session 208. Now the sixth agent puts both waits on the same clock. Try changing just the dependency and see how many minutes you can still prove. This lab has its own examples, so no earlier installation is required.

## Choose your lab

| What you want | How to run it | What survives |
|---|---|---|
| Play the case | [Offline walkthrough](#play-offline) | Recorded examples only |
| Test SQL on a GitHub VM | [Run the 15-minute maximum workflow](sql/agents/README.md#use-a-github-vm-for-one-investigation) | Test logs. The temporary database is removed |
| Keep your history | [Full SQL lab](sql/agents/README.md#keep-the-evidence-on-your-own-computer) · [SQL Server 2025 Developer download](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) | Evidence, reports and reviewed lessons in SQL Server |

The full lab runs six C# agents with local Ollama `qwen3-embedding:0.6b` and SQL Server 2025 native 1,024-dimensional vectors. Use the current source and the [SQL setup guide](sql/agents/README.md). The portable C# lab runs all six agents without a model call. The offline browser plays back their reports.

## Play offline

[Download the ZIP](https://github.com/mfuller333/SaturdayExportIII/archive/HEAD.zip) and extract it. Open `docs/index.html` in your browser with the rest of the `docs` folder beside it. Playback needs no installation or database. To play directly on GitHub, [choose your first lead](lab/README.md).

Pick the shared gate. Drag the clock to 05:27, then 05:28. Who’s still waiting? Predict how many minutes the writer added. Open the agent traces. Switch to two independent paths and make the same prediction again.

The offline page replays [five reports](docs/cases.js) recorded by C#. All evidence is synthetic. The animation compresses the clock. To run the six investigators live, start the local app below.

## Run it locally

Use the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Run these commands from the folder containing [SaturdayExportIII.csproj](SaturdayExportIII.csproj).

```console
dotnet restore --locked-mode
dotnet build -c Release --no-restore -warnaserror
dotnet run -c Release --no-build -- test
dotnet run -c Release --no-build -- verify
dotnet run -c Release --no-build -- serve
```

Open [http://127.0.0.1:8766/](http://127.0.0.1:8766/) on that computer. The [local server](Program.cs) runs C# against the synthetic captures. Try [the shared case as JSON](http://127.0.0.1:8766/api/run/shared) while the app is running. Press Ctrl+C to stop. The main exercise requires no SQL Server, GPU, paid inference or cloud credentials.

### Windows package

The [build workflow](.github/workflows/checks.yml) includes a Windows x64 package. If a successful main build has produced one, sign in to GitHub, open its Actions run and download `SaturdayExportIII-win-x64` under Artifacts. Extract the entire archive and run `SaturdayExportIII.exe`. Use the same loopback address above. The package includes the runtime and expires from Actions after 14 days. The source build works independently of Actions.

## Replay the evidence

After building, run one case or omit its name to print all five. Try this pair before looking at the answers.

```console
dotnet run -c Release --no-build -- run shared
dotnet run -c Release --no-build -- run parallel
```

Both runs start at 05:00. The query waits on 142, which waits on 208. Count 05:10 to 05:28 once. The writer stalls from 05:26 to 05:40. We know the query held up required work for 18 minutes in every case. The part we're investigating is the writer.

The [interval sweep](Engine.cs) clips complete intervals to the run, sorts by start and extends each merged interval to the furthest end seen. We include the start and exclude the end. The two stalls cover `18 + 14 − 2 = 30` minutes of clock time. Now ask when the file could have gone out if I’d fixed just the writer.

<details>
<summary>See the five verdicts</summary>

| Case | Finish | Known coverage | Writer added | Delay explained | Open |
| --- | --- | ---: | ---: | ---: | ---: |
| `shared` | 06:24 | 30 | 12 | 30 | 0 |
| `parallel` | 06:12 | 30 | 0 | 18 | 0 |
| `unknown` | 06:24 | 30 | Unknown | 18 | 12 |
| `gap` | 06:24 | 18 | Unknown | 18 | 12 |
| `nested` | 06:24 | 30 | 12 | 30 | 0 |

All durations are minutes. The baseline has 54 minutes of required work and none of these extra stalls. The main path lost 18 verified minutes to blocking in every case.

- **Shared gate.** The query supplies the file rows. An earlier batch can still be in the writer's buffer when the query blocks. This simplified replay stops the delivery clock for either stall. It gives no credit for work that might overlap in a real pipeline. The file goes out at 06:24. Fix just the writer and it goes out at 06:12.
- **Independent paths.** The writer reads a batch staged before 05:00. A separate query checks that batch against the load totals. The writer closes the file at 05:52 (38 + 14 minutes). The check passes at 06:12 (54 + 18). Both are required. Fix the writer and the file closes at 05:38. I've stretched a twenty-minute coffee break to thirty-four minutes. The customer still gets the file at 06:12.
- **Missing dependency.** A separate trace establishes 54 minutes of required work plus 18 minutes lost to blocking with no catch-up. Release before 06:12 is impossible in this replay. The missing writer handoff leaves twelve minutes unexplained at 06:24. I cannot predict savings from either fix. Without the query evidence too, even the 18 minutes would be a wait observation only.
- Missing end time. The open writer interval stays in the evidence. Only complete intervals contribute to the totals.
- Nested waits. A pause inside the lock and two touching writer intervals arrive out of order. The raw total rises to 34. The clock still covers 30.

</details>

If I get one fix in either complete example, I fix the lock. With the remaining waits held fixed, the shared gate finishes at 06:08. On independent paths the totals pass at 05:54 and the file is already closed. Fixing only the writer gives me 06:12 in both runs.

## Follow the six investigators

[Engine.cs](Engine.cs) schedules six deterministic C# workers against one capture. Each can spend up to six read-only tool calls. Each trace shows what it read and why it stopped.

| Agent | Question | Follow-up |
| --- | --- | --- |
| Timing | Did runtime change? | Compare the actual start with the schedule. |
| Locks | Was there a material wait? | Walk from the direct owner to the head. Stop on a cycle, gap or exhausted budget. |
| Plan | Do completed reads and plan match? | A discrepancy warrants review. |
| Load order | Were statistics current after the load? | If maintenance ran early, check whether the plan changed. |
| Institutional Memory | What did the last DBA want checked? | Verify timestamps and dependency evidence before using the advice. |
| I/O & Storage | Did the writer hold up delivery? | Check the join and, when independent, the writer’s usual work. |

The workers share a two-second deadline. A timeout leaves the calculation unfinished and the local API returns HTTP 504. The agents check cancellation at tool boundaries. The deadline covers investigation only. It cannot forcibly stop a tool that ignores cancellation.

## Try to break it

After the Release build, run any command in this table from the project root.

| Command | What to look for |
| --- | --- |
| `dotnet run -c Release --no-build -- test` | [Interval tests](EngineTests.cs), alternate head 317, cancellation, MCP, approval, regression, budgets and local HTTP checks. |
| `dotnet run -c Release --no-build -- regression` | The average improves. [Case 10](Regression.cs) gets worse. The gate catches it. |
| `dotnet run -c Release --no-build -- gate 0.15` | Both protected cases keep their reviewed answer. Try `0.30` for an intentional nonzero exit. |
| `dotnet run -c Release --no-build -- review` | [Review a synthetic proposal](Review.cs). Approval previews SQL and records a local decision. No SQL runs. |
| `dotnet run -c Release --no-build -- budget` | [Simulate one day](Budget.cs). Each optional explanation reserves tokens before dispatch. Model calls stay at zero. |
| `dotnet run -c Release --no-build -- benchmark` | Time 100 local HTTP reports each at up to 1, 5, 10 and 20 concurrent requests. Each round gets five warm-ups. Every response must match the expected report. |

The benchmark measures loopback HTTP with small synthetic inputs. It tells you how this lab runs on your machine. It cannot size a production collector or predict SQL Server latency.

### Memory, review and SQL

The [MCP walkthrough](docs/GUARDS.md) starts a standard-input and standard-output server with one read-only tool, `search_reviewed_lessons`. It serves fixed examples. The same guide covers the 30-second approval window, the local review log and the regression gate.

Use [Timeline.sql](sql/Timeline.sql) in a SQL Server 2025 test session to replay the clock in T-SQL. The [optional vector exercise](sql/README.md) compares exact and approximate search in an isolated sandbox. It requires additional setup, creates permanent objects and may incur model charges. Leave it out for a fully local C# investigation.

## Extend it

Change only a copy of the independent case. Keep the writer stall's start at 05:26 and extend its end to 06:06 (minute 66). The writer now needs 38 + 40 minutes, so set Runtime to 78 as well. The check finishes at 06:12, but the file closes at 06:18. Six of the extra 26 minutes reach the customer. Leave Runtime at 72 as a negative control. The engine must reject a release before file close. Both checks are in [EngineTests.cs](EngineTests.cs).

See [Contributing](CONTRIBUTING.md) for updating the recorded replay, [agent instructions](AGENTS.md) for evidence rules and [Security](SECURITY.md) for local boundaries and private reporting.

[Part I lab](https://github.com/mfuller333/SaturdayExport) · [Part II lab](https://mfuller333.github.io/SaturdayExportII/) · [All labs](https://sqlinsider.com/labs/)

Mike Fuller · Senior Engineer, Database Architect, DBA, AI · [SQL Server Insider](https://sqlinsider.com/)
