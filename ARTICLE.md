# Saturday Export · Part III · Where Did Those 12 Minutes Go?

Mike Fuller · SQL Server Insider

![A masked raccoon makes off with a glowing slice of the clock while the newest investigator gives chase.](docs/heist.jpg)

I sent five agents looking for thirty missing minutes. They found eighteen. So I hired a sixth to find the other twelve.

It came back with fourteen.

Apparently, I’ve taught my AI how to bill overtime.

All six agents in the portable lab run in C# without a model call. The offline browser plays back five reports from the same engine.

[Read Part II](https://sqlinsider.com/2026/12/22/beyond-bedrock-building-an-ai-assistant-that-learns/) · [Play on GitHub](lab/README.md) · [Download the lab](https://github.com/mfuller333/SaturdayExportIII/archive/HEAD.zip) · [Follow the C# investigation](Engine.cs)

<details>
<summary>Open the case file</summary>

[The evidence](#the-evidence) · [Six agents](#six-agents-on-one-clock) · [C#](#how-i-count-a-minute-once) · [SQL Server](#the-sql-server-version) · [Vectors](#what-if-the-vector-search-is-perfect) · [Case 10](#case-10-gets-a-permanent-job) · [Load test](#how-long-did-the-dba-wait)

</details>

## The Evidence

The export starts at 5:00 a.m. It normally takes 54 minutes. The file is due at 5:54. On both Saturdays in Part II, the job finished successfully at 6:24.

SQL Server Agent gave me a green check mark. The gentleman waiting for the file gave me a phone call.

I’m picking up where we left off on the second Saturday, the one labeled **Today** in the Part II lab. The plan looked fine. The export waited on session 142, which was waiting on 208. I counted those eighteen minutes once. That left me twelve minutes short.

For this lab, I added a trace from the application writing the file.

| Who stopped making progress? | From | Until | Minutes |
| --- | --- | --- | ---: |
| Query worker waiting on the lock | 5:10 | 5:28 | 18 |
| File writer stalled on output | 5:26 | 5:40 | 14 |

If the query’s been blocked since 5:10, what’s the writer doing at 5:26?

It could be flushing a batch it got before the lock. Or it could have *all* the rows already. Those two lines in my trace don’t tell me which.

At 5:26 both workers are stuck. At 5:28 the lock clears. That gives me two minutes of overlap. Eighteen plus fourteen minus two equals thirty.

Well, that was easy. I’ll close the ticket.

One question first. If I fix every one of those fourteen minutes at the writer, what time does the customer get the file?

## Pick a Suspect Before You Run the Lab

I made two versions of the export. Both start at 5:00. Same lock, same file stall, right down to the timestamps. I gave each a normal runtime of 54 minutes without either of these extra waits.

- **Shared gate.** The query feeds the writer. The writer can still be flushing an earlier batch when the query blocks. For this replay, either stall stops the whole stage. Nobody makes up the lost time.
- **Independent paths.** Say I’ve already staged all the rows for Saturday’s file before 5:00. The writer reads that batch. A separate SQL query checks the batch against the totals recorded by the load. I won’t release the file until the writer closes it and the totals match.

I’ve got time to fix one of them before next Saturday. Which one would you pick?

Just you, six agents and two suspects.

I’ll wait.

[Download the lab](https://github.com/mfuller333/SaturdayExportIII/archive/HEAD.zip), extract it and open `docs/index.html` in your browser. Drag the clock from 5:26 to 5:28 and watch which wait ends. Make your prediction. On independent paths, jump to **File closed** and **Totals verified** in the report. What’s the customer waiting for?

<details>
<summary>Run the lab locally</summary>

The browser version plays recorded C# cases. To run the agents yourself, open the project folder with the .NET 10 SDK installed.

```console
dotnet restore --locked-mode
dotnet build -c Release --no-restore -warnaserror
dotnet run -c Release --no-build -- run shared
dotnet run -c Release --no-build -- run parallel
```

Prefer to click through the live C# version? Run `dotnet run -c Release --no-build -- serve` and open [the local lab](http://127.0.0.1:8766/). Ctrl+C stops it. All the incidents are invented.

</details>

## Six Agents on One Clock

The [C# coordinator](Engine.cs) hands the same snapshot to six investigators. Each can make up to six read-only tool calls. They share a two-second investigation deadline. If the group misses it, the coordinator declines to assign the delay.

<details>
<summary>Read the six agent reports</summary>

| Investigator | First question | When does it stop? |
| --- | --- | --- |
| Timing | Did we start late? | It compares the actual start with the schedule after confirming excess runtime. Both say 5:00. |
| Locks | Who held up the export? | It follows 142 to 208. A missing row, cycle or exhausted budget leaves the head unresolved. |
| Plan | Did we do more work? | The completed plan is unchanged and reads are back at 1.2 million. |
| Load order | Did statistics run too early? | The load ended at 4:52. Statistics followed at 4:56. |
| Institutional Memory | What did we learn last time? | It checks the reviewed advice against this writer trace and the available dependency evidence. |
| I/O & Storage | Did delivery have to wait for this writer? | It checks the timestamps, then the dependency. On an independent path it asks one more question about normal writer work. |

</details>

Six agents, two suspects. I can hear the guy waiting for his file asking why I needed the other four.

Because I’ve spent enough Saturdays fixing what was wrong *last* Saturday.

### One Shared Gate

The stage needs 54 minutes of progress. Can the query get ahead after the lock clears at 5:28? In a real pipeline, maybe. Here I’ve given it no credit for getting ahead. The next batch can’t move until 5:40. From 5:10 to 5:40 at least one requirement is unavailable. It finishes at 6:24. Leave the lock in place and remove the writer stall. The stage finishes at 6:12.

There are my twelve minutes. From 5:28 to 5:40 the writer was the only thing keeping that stage from moving.

### Two Independent Paths

At 5:52 the writer closes the file. The query’s still running.

“Mike, how’d you write the last row if the query hasn’t finished?”

The writer reads Saturday’s batch straight from staging. The last row was there before 5:00. So was the first one.

All I need from the query that’s still running is a yes or a no. Do the totals match?

The writer spent 38 minutes writing and 14 minutes stalled. The totals query needs 54 minutes of work and spends another 18 waiting on the lock. At 6:12 the totals check out and I release the file.

Now suppose I spend my entire weekend tuning the writer. I get rid of all fourteen minutes. It finishes at 5:38.

Congratulations to me. I’ve just turned a twenty-minute coffee break into a thirty-four-minute coffee break.

I give myself a little pat on the back. The customer gives me another phone call.

His file still arrives at 6:12. Eighteen minutes late.

<a id="the-case-id-bring-to-a-design-review"></a>
### It Made Sense Before the Meeting

Now I go back to the run that finished at 6:24 and take away one piece of evidence.

The lock still clears at 5:28. The writer starts moving again at 5:40. The file is thirty minutes late.

Let’s say I put my theory in a pie chart and take it to the design review. The lock gets eighteen minutes. I give the writer the other twelve.

“How’d you figure the writer cost us twelve minutes?”

“Thirty minus eighteen.”

“Mike, I can subtract. How do you know we were waiting on the writer?”

I don’t. I took out the handoff trace.

So I’m right back where I was in Part II.

I sent six agents looking for twelve missing minutes and somehow ended up defending a pie chart.

On the bright side, I’ve managed to reduce the number of unexplained minutes from twelve to twelve.

**In color.**

<details>
<summary>Compare the three runs</summary>

Run `dotnet run -c Release --no-build -- run unknown` after building the lab.

| Case | Released | Wait coverage | Extra time explained | Still open |
| --- | --- | ---: | ---: | ---: |
| Shared gate | 6:24 | 30 min | 30 min | 0 min |
| Independent paths | 6:12 | 30 min | 18 min | 0 min |
| Missing dependency | 6:24 | 30 min | 18 min | 12 min |

</details>

I kept a separate trace of the work the export had to finish. It needed 54 minutes, spent another eighteen behind the lock and never caught up. The earliest that file could have gone out was 6:12.

That tells me why he didn’t get it at 5:54. It doesn’t tell me why he was still waiting at 6:12. Or how much time fixing either problem would have saved him.

I’d ask what fed the writer, when each worker finished and what finally released the file. Until I get that evidence, twelve minutes are still unexplained.

A match down to the minute can be a very convincing coincidence.

## How I Count a Minute Once

I put each timestamp on one clock, in minutes since 5:00. A wait includes its start and excludes its end. If one wait ends at 5:28 and another starts at 5:28, they touch. They don’t overlap. I clip each complete interval to the run, sort them and keep the furthest end I’ve reached.

<details>
<summary>See the C# behind the timing</summary>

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

</details>

Now try `nested`. I slipped another writer pause inside the lock and handed the remaining pieces back out of order. The raw total jumps to 34. The clock still says 30.

In `gap`, somebody forgot to log when the writer resumed. My assistant counts only the completed eighteen minutes. It leaves the writer’s impact unknown. Putting 6:24 in every empty end-time column would make this report a whole lot easier to write. It would also make me the author of the evidence.

The coordinator replays the shared gate with the lock alone, then with the merged waits. For independent paths it compares the later finish with and without the writer stall.

```csharp
impact = Math.Max(lockOnly, writerFinish.Value) - Math.Max(lockOnly, side);
```

For the independent case that’s `max(72, 52) − max(72, 38)`. Zero. A fourteen-minute stall really happened. The customer never saw it.

## I Found Two More Minutes

Here’s a pencil-and-paper check on the shared gate. Keep the workload and remaining stall times fixed. Start with the 6:24 finish.

| What would I fix? | New finish | Time saved |
| --- | --- | ---: |
| Writer alone | 6:12 | 12 min |
| Lock alone | 6:08 | 16 min |
| Both | 5:54 | 30 min |

Hang on. Twelve plus sixteen is twenty-eight.

From 5:26 to 5:28, clearing either problem by itself leaves the other one in the way. I only get those two minutes back when I fix both. That’s why I like asking, “What time will the file arrive if we make this change?” It makes for a much shorter meeting than deciding which department owns 5:27.

## The SQL Server Version

<details>
<summary>See the SQL behind the timeline</summary>

You can run [Timeline.sql](sql/Timeline.sql) in a SQL Server 2025 test database. It uses table variables, checks the five cases and throws if the expected results change. Here’s the bit I’d look at twice.

```sql
MAX(B) OVER (PARTITION BY RunId, x.Lane
             ORDER BY A, B, SampleId
             ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING) AS PriorEnd
```

</details>

A and B are the clipped start and end. Suppose the first wait runs from minute 0 to 10. The second sits inside it, from 2 to 3. The next starts at 8. A simple `LAG` of the end sees 3 and invents a gap. The running maximum still sees 10. We’re inside the first wait.

The script makes one pass across the common clock and another for each branch. In an actual investigation I’d keep the original timestamp precision, instance, run ID, task ID and dependency. A cumulative wait total won’t put a start time on a stalled write. And I’d want the application’s side of the story before I went shopping for faster storage.

So, did the writer cost my customer twelve minutes?

At the shared gate, yes. On independent paths, zero. Take away the writer’s handoff and I still owe the customer an answer.

Now suppose the next Saturday looks exactly like this one. What if my assistant remembers the answer and skips the investigation?

## What If the Vector Search Is Perfect?

In Part II I picked the coordinates so the wrong lesson would score 1.00. This time I want to know what happens when I give the search engine every opportunity to get it right.

The offline lab starts with a small [reviewed catalog](Memory.cs). It reminds me to count the overlap once. If I’m missing a timestamp, the I/O agent asks for it. No lesson can tell me what time it was.

A perfect match for a missing timestamp is a little like winning a watch with no hands. Nice watch. What time is it?

In the [full SQL Server 2025 lab](sql/agents/README.md), I run the shared case, approve a lesson and then switch to the independent paths. Same waits. Different dependency. The evidence scores 0.80 against the shared case. The cutoff is 0.95, so the shared lesson stays on the shelf.

Good. Otherwise, I’ve just taught six agents to make the same mistake faster.

The agent lab uses 1,024-dimensional embeddings. I used a separate 768-dimensional experiment to compare exact and approximate search on 100 synthetic lessons. All ten IDs matched in six runs. The median over [six pairs of 1,000 lookups](sql/BatchTiming.sql) was 0.257 ms per exact lookup and 1.125 ms with the index, including result table work. The first answer I could use came in fifth. Lesson 41 told me to get the missing trace.

<details>
<summary>Compare vector searches</summary>

A local MCP client can request the overlap check through `search_reviewed_lessons`. The [walkthrough](docs/GUARDS.md) includes the complete exchange.

For the optional experiment, [VectorLab.sql](sql/VectorLab.sql) uses an approved external embedding model to turn 100 synthetic lessons and a question into 768-dimensional vectors with `AI_GENERATE_EMBEDDINGS`. The lab stores those lessons in a base table and builds a cosine index with `CREATE VECTOR INDEX`. [Compare.sql](sql/Compare.sql) compares the ten closest exact matches from `VECTOR_DISTANCE` with the ten returned by `VECTOR_SEARCH`. Nine shared IDs would give me 90% recall at ten. I’d also read the execution plan to make sure the index did the work before I started bragging about the speed.

The [sandbox instructions](sql/README.md) cover the base table, model, index format and opt-in. Microsoft lists [vector indexes and approximate search](https://learn.microsoft.com/en-us/sql/t-sql/functions/vector-search-transact-sql?view=sql-server-ver17) in preview for SQL Server 2025. The external model can send data off the server and incur charges. Skip this extension to keep the exercise local.

</details>

Even if all ten results match the exact search, I still need to know which worker held up the file. I can get 100% on the search and have twelve minutes of explaining to do.

## Hold My Coffee

At 5:17 I capture session 208. The lock clears at 5:28. I come back with coffee at 5:30, type 208 into my favorite diagnostic script and get a perfectly good answer about an entirely different connection.

My coffee was still hot. My evidence was already stale.

Apparently, 208 rents by the minute.

<details>
<summary>Test the review gate</summary>

Try `dotnet run -c Release --no-build -- review`. In a separate simulation, watch [the review gate](Review.cs) catch a reused session ID, a different transaction, a large open transaction and an expired sample. Then type `APPROVE` within thirty seconds at the terminal. You get to see a read-only metadata query. Nothing executes against SQL Server.

I picked thirty seconds and 1,024 MiB of transaction log usage as exercise limits. Log usage alone won’t tell me how long a rollback would take. The only thing this exercise writes is a synthetic review record in your local application data folder.

</details>

Approval buys you a preview. Nobody gets a button to end a session.

## Case 10 Gets a Permanent Job

Remember the little ranking model I trained on six examples? Giving verified history 30% of the score improved the next four answers from two right to three. Unfortunately, one of the two it used to get right was Case 10.

I gave that case a job in [the release gate](Regression.cs).

<details>
<summary>Run the release checks</summary>

```console
dotnet run -c Release --no-build -- regression
dotnet run -c Release --no-build -- gate 0.15
```

The demonstration passes when it catches the bad change. The second command checks a candidate that preserves both previously correct answers. Now try this one separately. I want it to fail.

```console
dotnet run -c Release --no-build -- gate 0.30
```

Case 10 switches from the reviewed answer A to B. The command returns a nonzero exit code. Now I’ve got a way to stop that change in a build.

</details>

I’ll need fresh cases to grade the next version. By now I’ve practically handed it a copy of the exam.

## How Long Did the DBA Wait?

<details>
<summary>Time the assistant</summary>

```console
dotnet run -c Release --no-build -- test
dotnet run -c Release --no-build -- verify
dotnet run -c Release --no-build -- budget
dotnet run -c Release --no-build -- benchmark
```

The [engine tests](EngineTests.cs) compare the merge against a minute-by-minute reference on 500 generated sets. The verification command checks that the recorded browser reports still agree with the C# engine.

</details>

The [budget simulator](Budget.cs) gives an optional summary up to 2,000 input tokens and 250 output tokens. If the response uses 110, I get 140 back. Lose the response and I keep the reservation. I’ve seen enough duplicate charges in this story.

The [HTTP exercise](Program.cs) runs five warm-ups and times 100 reports at each concurrency limit of 1, 5, 10 and 20. It checks every response against the local engine and prints the 95th percentile. That’s how long a client waited on this machine. It doesn’t include a live SQL collection or a trip to an embedding service.

## What I’d Tell the Guy Waiting for His File

If I get one fix before next Saturday, I’m going after the lock.

At the shared gate, that gets him his file at 6:08. Fixing the writer alone gets it there at 6:12. I need both fixes to make 5:54.

On independent paths, the file’s already closed at 5:52. Take away the lock and the totals check out at 5:54. He gets his file on time.

I hired a sixth agent to investigate the writer. It talked me into fixing the lock.

And if I’m missing that handoff trace, I still owe him a phone call.

I started this trying to teach an assistant how to investigate a slow export. Somewhere along the way it got pretty good at asking me a question I should have been asking all along.

“What time does the customer get the file?”

It’s 6:12 that Saturday morning. My kids are at the breakfast table waiting for me. I’m at my desk waiting for the file.

“Dad, are you coming?”

“I need another twelve minutes.”

The file shows up at 6:24. So do I.

That’s why I want 5:54 back.

And if my sixth agent puts in for overtime, I’m approving it. It can take the time off next Saturday. So can I.

— Mike
