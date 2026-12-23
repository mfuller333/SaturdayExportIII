# Saturday Export · Part III — Where Did Those 12 Minutes Go?

Mike Fuller · SQL Server Insider

![A masked raccoon makes off with a glowing slice of the clock while the newest investigator gives chase.](docs/heist.jpg)

I sent five agents looking for thirty missing minutes. They found eighteen. So I hired a sixth to find the other twelve.

It came back with fourteen.

Apparently, I’ve taught my AI how to bill overtime.

[Read Part II](https://sqlinsider.com/2026/12/22/beyond-bedrock-building-an-ai-assistant-that-learns/) · [Play on GitHub](lab/README.md) · [Download the lab](https://github.com/mfuller333/SaturdayExportIII/archive/refs/heads/main.zip) · [Follow the C# investigation](Engine.cs)

[The evidence](#the-evidence) · [Six agents](#six-agents-on-one-clock) · [C#](#how-i-count-a-minute-once) · [SQL Server](#the-sql-server-version) · [Vectors](#what-if-the-vector-search-is-perfect) · [Case 10](#case-10-gets-a-permanent-job) · [Load test](#how-long-did-the-dba-wait)

## The evidence

The export starts at 5:00 a.m. It normally takes 54 minutes. The file is due at 5:54. On the Saturday that started all this, the job finished successfully at 6:24.

SQL Server Agent gave me a green check mark. The gentleman waiting for the file gave me a phone call.

In Part II, the export waited on session 142, which was waiting on 208. I counted those eighteen minutes once. Today I’ve got something I didn’t have when I wrote that story. I built a second trace for the lab, this time from the application writing the file.

| Who stopped making progress? | From | Until | Minutes |
| --- | --- | --- | ---: |
| Query worker waiting on the lock | 5:10 | 5:28 | 18 |
| File writer stalled on output | 5:26 | 5:40 | 14 |

How’s the writer doing anything if the query is blocked? It already has a buffer full of rows. Two different workers, same export. The writer can be struggling to get rid of the last batch while the query is waiting to get the next one.

At 5:26 both workers are stuck. At 5:28 the lock clears. That gives me two minutes of overlap. Eighteen plus fourteen minus two equals thirty.

Well, that was easy. I’ll close the ticket.

One question first. If I fix every one of those fourteen minutes at the writer, what time does the customer get the file?

## Pick a suspect before you run the lab

I made two versions of the export. Both start at 5:00. Same lock, same file stall, right down to the timestamps. I gave each a normal runtime of 54 minutes without either of these extra waits.

- In one version, both workers have to be ready for the next batch to advance. Either stall stops the same required work.
- In the other, I let the two paths run independently and wait for both to finish. The query path needs 54 minutes of useful work. The writer needs 38.

Pick the run where fixing the writer gets the file there twelve minutes sooner. Then pick the run where it buys you absolutely nothing.

[Download the lab](https://github.com/mfuller333/SaturdayExportIII/archive/refs/heads/main.zip), extract it and open `docs/index.html` in your browser. Drag the clock from 5:26 to 5:28 and watch which wait ends. Give the assistant your answer before you look at its report.

The browser version plays recorded C# cases. To run the agents yourself, open the project folder with the .NET 10 SDK installed.

```console
dotnet restore --locked-mode
dotnet build -c Release --no-restore -warnaserror
dotnet run -c Release --no-build -- run shared
dotnet run -c Release --no-build -- run parallel
```

Prefer to click through the live C# version? Run `dotnet run -c Release --no-build -- serve` and open [the local lab](http://127.0.0.1:8766/). Ctrl+C stops it. All the incidents are invented.

## Six agents on one clock

The [C# coordinator](Engine.cs) hands the same snapshot to six investigators. Each can make up to six read-only tool calls. They share a two-second investigation deadline. If the group misses it, the coordinator declines to assign the delay.

| Investigator | First question | When does it stop? |
| --- | --- | --- |
| Timing | Did we start late? | It compares the actual start with the schedule after confirming excess runtime. Both say 5:00. |
| Locks | Who held up the export? | It follows 142 to 208. A missing row, cycle or exhausted budget leaves the head unresolved. |
| Plan | Did we do more work? | The completed plan is unchanged and reads are back at 1.2 million. |
| Load order | Did statistics run too early? | The load ended at 4:52. Statistics followed at 4:56. |
| Memory | What did we learn last time? | It checks the reviewed advice against this writer trace and the available dependency evidence. |
| I/O & Storage | Did delivery have to wait for this writer? | It checks the timestamps, then the dependency. On an independent path it asks one more question about normal writer work. |

That last question is the one I’d pay the sixth investigator to ask.

### One shared gate

The stage needs 54 minutes of progress. From 5:10 to 5:40 at least one requirement is unavailable. It finishes at 6:24. Leave the lock in place and remove the writer stall. The stage finishes at 6:12.

There are my twelve minutes. From 5:28 to 5:40 the writer was the only thing keeping that stage from moving.

### Two independent paths

The query takes 54 plus 18 minutes. That gets me to 6:12. The writer takes 38 plus 14 and finishes at 5:52. The file can leave when both are done.

I can spend the weekend tuning the writer and have it finish at 5:38. Congratulations to me. I’ve taken a worker that finished twenty minutes early and made it finish thirty-four minutes early. The customer still gets the file at 6:12.

### The case I’d bring to a design review

Run `dotnet run -c Release --no-build -- run unknown`. The export finishes at 6:24. Both waits are right there. They still cover exactly thirty minutes. This time I took out the evidence showing how the writer fits into delivery.

| Case | File ready | Wait coverage | Extra time explained | Still open |
| --- | --- | ---: | ---: | ---: |
| Shared gate | 6:24 | 30 min | 30 min | 0 min |
| Independent paths | 6:12 | 30 min | 18 min | 0 min |
| Missing dependency | 6:24 | 30 min | 18 min | 12 min |

That third row is as close as I can get to the original mystery from Part II. I know the lock stopped required work. I still need the handoff between the workers, the time each finished and the event that released the file. A match down to the minute can be a very convincing coincidence.

## How I count a minute once

I put each timestamp on one clock, in minutes since 5:00. A wait includes its start and excludes its end. A handoff at exactly 5:28 costs me nothing. I clip each complete interval to the run, sort them and keep the furthest end I’ve reached.

This is the merge in [Engine.cs](Engine.cs).

```csharp
public static SpanMinutes[] Merge(IEnumerable<SpanMinutes> spans, int runtime)
{
    List<SpanMinutes> union = [];
    foreach (var s in Clip(spans, runtime).OrderBy(s => s.Start).ThenBy(s => s.End))
    {
        if (union.Count == 0 || s.Start > union[^1].End)
            union.Add(s);
        else if (s.End > union[^1].End)
            union[^1] = new(union[^1].Start, s.End);
    }
    return union.ToArray();
}
```

Now try `nested`. I slipped another writer pause inside the lock and handed the remaining pieces back out of order. The raw total jumps to 34. The clock still says 30.

In `gap`, somebody forgot to log the writer’s finish. My assistant counts only the completed eighteen minutes. It leaves the writer’s impact unknown. Putting 6:24 in every empty end-time column would make this report a whole lot easier to write. It would also make me the author of the evidence.

The coordinator replays the shared gate with the lock alone, then with the merged waits. For independent paths it compares the later finish with and without the writer stall.

```csharp
impact = Math.Max(lockOnly, writerFinish.Value) - Math.Max(lockOnly, side);
```

For the independent case that’s `max(72, 52) − max(72, 38)`. Zero. A fourteen-minute stall really happened. The customer never saw it.

## I found two more minutes

Here’s a pencil-and-paper check on the shared gate. Keep the workload and remaining stall times fixed. Start with the 6:24 finish.

| What would I fix? | New finish | Time saved |
| --- | --- | ---: |
| Writer alone | 6:12 | 12 min |
| Lock alone | 6:08 | 16 min |
| Both | 5:54 | 30 min |

Hang on. Twelve plus sixteen is twenty-eight.

From 5:26 to 5:28, clearing either problem by itself leaves the other one in the way. I only get those two minutes back when I fix both. That’s why I like asking, “What time will the file arrive if we make this change?” It makes for a much shorter meeting than deciding which department owns 5:27.

## The SQL Server version

You can run [Timeline.sql](sql/Timeline.sql) in a SQL Server 2025 test database. It uses table variables, checks the five cases and throws if the expected results change. Here’s the bit I’d look at twice.

```sql
MAX(B) OVER (PARTITION BY RunId, x.Lane
             ORDER BY A, B, SampleId
             ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING) AS PriorEnd
```

A and B are the clipped start and end. Suppose the first wait runs from minute 0 to 10. The second sits inside it, from 2 to 3. The next starts at 8. A simple `LAG` of the end sees 3 and invents a gap. The running maximum still sees 10. We’re inside the first wait.

The script makes one pass across the common clock and another for each branch. In an actual investigation I’d keep the original timestamp precision, instance, run ID, task ID and dependency. A cumulative wait total won’t put a start time on a stalled write. And I’d want the application’s side of the story before I went shopping for faster storage.

## What if the vector search is perfect?

In Part II I picked the coordinates so the wrong lesson would score 1.00. This time I want to know what happens when I give the search engine every opportunity to get it right.

The offline lab starts with a small [reviewed catalog](Memory.cs). The agents can ask for the overlap check directly. A local MCP client can ask for the same check through `search_reviewed_lessons`. The [walkthrough](docs/GUARDS.md) includes the complete exchange. If a timestamp is missing, the catalog can tell me to go get it. It can’t tell me what time it was.

For the optional experiment, [VectorLab.sql](sql/VectorLab.sql) uses an approved external embedding model to turn 100 synthetic lessons and a question into 768-dimensional vectors with `AI_GENERATE_EMBEDDINGS`. The lab stores those lessons in a base table and builds a cosine index with `CREATE VECTOR INDEX`. [Compare.sql](sql/Compare.sql) compares the ten closest exact matches from `VECTOR_DISTANCE` with the ten returned by `VECTOR_SEARCH`. Nine shared IDs would give me 90% recall at ten. I’d also read the execution plan to make sure the index did the work before I started bragging about the speed.

The [sandbox instructions](sql/README.md) cover the base table, model, index format and opt-in. Microsoft lists [vector indexes and approximate search](https://learn.microsoft.com/en-us/sql/t-sql/functions/vector-search-transact-sql?view=sql-server-ver17) in preview for SQL Server 2025. The external model can send data off the server and incur charges. Skip this extension to keep the exercise local.

Even if all ten results match the exact search, I still need to know which worker held up the file. I can get 100% on the search and have twelve minutes of explaining to do.

## Hold my coffee

At 5:17 my synthetic capture shows session 208. I come back with coffee, type 208 into my favorite diagnostic script and get a perfectly good answer about an entirely different connection.

Try `dotnet run -c Release --no-build -- review`. Watch [the review gate](Review.cs) catch a reused session ID, a different transaction, a large open transaction and an expired sample. Then type `APPROVE` within thirty seconds at the terminal. You get to see a read-only metadata query. Nothing executes against SQL Server.

I picked thirty seconds and 1,024 MiB of transaction log usage as exercise limits. Log usage alone won’t tell me how long a rollback would take. The only thing this exercise writes is a synthetic review record in your local application data folder. Approval buys you a preview. Nobody gets a button to end a session.

## Case 10 gets a permanent job

Remember the little ranking model I trained on six examples? Giving verified history 30% of the score improved the next four answers from two right to three. Unfortunately, one of the two it used to get right was Case 10.

I gave that case a job in [the release gate](Regression.cs).

```console
dotnet run -c Release --no-build -- regression
dotnet run -c Release --no-build -- gate 0.15
```

The demonstration passes when it catches the bad change. The second command checks a candidate that preserves both previously correct answers. Now try this one separately. I want it to fail.

```console
dotnet run -c Release --no-build -- gate 0.30
```

Case 10 switches from the reviewed answer A to B. The command returns a nonzero exit code. Now I’ve got a way to stop that change in a build. I’ll need fresh cases to evaluate the next model. These four have seen the exam.

## How long did the DBA wait?

```console
dotnet run -c Release --no-build -- test
dotnet run -c Release --no-build -- verify
dotnet run -c Release --no-build -- budget
dotnet run -c Release --no-build -- benchmark
```

The [engine tests](EngineTests.cs) compare the merge against a minute-by-minute reference on 500 generated sets. The verification command checks that the recorded browser reports still agree with the C# engine.

All six agents run without a model call. The [budget simulator](Budget.cs) gives an optional summary up to 2,000 input tokens and 250 output tokens. If the response uses 110, I get 140 back. Lose the response and I keep the reservation. I’ve seen enough duplicate charges in this story.

The [HTTP exercise](Program.cs) runs five warm-ups and times 100 reports at each concurrency limit of 1, 5, 10 and 20. It checks every response against the local engine and prints the 95th percentile. That’s how long a client waited on this machine. It doesn’t include a live SQL collection or a trip to an embedding service.

## What I’d tell the guy waiting for his file

If we confirm the shared gate, fixing the writer gets him his file at 6:12. Fix both problems and we’re back to 5:54. If the writer finishes twenty minutes early, I’ll leave it alone. And if all I’ve got are two matching totals, I still owe him a phone call.

I started this trying to teach an assistant how to investigate a slow export. Somewhere along the way it got pretty good at asking me a question I should have been asking all along.

“What time does the customer get the file?”

I’d like to get that back to 5:54. Somewhere there’s a DBA who’d love to finish breakfast with the kids without saying, “Give me twelve more minutes.”

And if my sixth agent puts in for overtime, I’m approving it. It can take the time off next Saturday. So can I.

— Mike
