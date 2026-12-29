using System.Diagnostics;
using System.Globalization;

// All event times are minute offsets from 05:00 on one synthetic clock.
public sealed record CaptureInterval(string Source, int Start, int? End);
public readonly record struct SpanMinutes(int Start, int End);
public sealed record AgentResult(string Name, int Calls, string[] Trace, string Stop);
public sealed record Report(
    string Scenario, string Title, string Start, string Finish, int Baseline, int Runtime, int Extra,
    int Raw, int Overlap, int Covered, int LockMinutes, int? WriterMinutes, int? WriterImpact,
    int Explained, int Unexplained, int? HeadBlocker, CaptureInterval[] Intervals, SpanMinutes[] Merged,
    AgentResult[] Agents, string Verdict, string Next, int? ProducerFinish, int? WriterFinish);

public static class Investigation
{
    public static string[] Cases => ["shared", "parallel", "unknown", "gap", "nested"];
    public const int ToolLimit = 6;
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(2);

    // [Start, End). Missing bounds belong in the evidence log, never in the arithmetic.
    private static IEnumerable<SpanMinutes> Clip(IEnumerable<SpanMinutes> spans, int runtime)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(runtime);
        foreach (var span in spans)
        {
            if (span.End < span.Start)
                throw new ArgumentException("A wait ends before it starts.", nameof(spans));
            int from = Math.Max(0, span.Start), to = Math.Min(runtime, span.End);
            if (from < to) yield return new(from, to);
        }
    }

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

    // Replay one branch. Only pauses that begin before this branch finishes can delay it.
    // The input must already be clipped, sorted and merged.
    internal static int FinishAfter(int usefulMinutes, IEnumerable<SpanMinutes> union)
    {
        int finish = usefulMinutes;
        foreach (var pause in union)
        {
            if (pause.Start >= finish) break;
            finish = checked(finish + (pause.End - pause.Start));
        }
        return finish;
    }

    // Each fixture independently establishes the required query path and its 54-minute baseline.
    // Gate describes how the writer participates. Unknown removes only the writer dependency.
    // In Parallel, ProducerFinish is the totals check. The file rows were staged before 05:00.
    internal enum Gate { Shared, Parallel, Unknown }
    internal sealed record Evidence(string Id, string Title, int Runtime, Gate Gate, CaptureInterval[] Writes)
    {
        public int Started { get; init; } = 300;
        public int Scheduled { get; init; } = 300;
        public int Baseline { get; init; } = 54;
        public int WriterWork { get; init; } = 38;
        public CaptureInterval Lock { get; init; } = new("lock", 10, 28);
        public int DirectOwner { get; init; } = 142;
        public IReadOnlyDictionary<int, int?> Owners { get; init; } = new Dictionary<int, int?>
            { [142] = 208, [208] = null };
        public bool PlanChanged { get; init; } = false;
        public int Reads { get; init; } = 1_200_000;
        public int NormalReads { get; init; } = 1_200_000;
        public int LoadFinished { get; init; } = 292;
        public int StatsUpdated { get; init; } = 296;
    }

    internal static Evidence Snapshot(string id)
    {
        CaptureInterval[] writer = [new("writer", 26, 40)];
        return id switch
        {
            "shared" => new(id, "One shared gate", 84, Gate.Shared, writer),
            "parallel" => new(id, "Two independent paths", 72, Gate.Parallel, writer),
            "unknown" => new(id, "Missing dependency", 84, Gate.Unknown, writer),
            "gap" => new(id, "Missing end time", 84, Gate.Shared, [new("writer", 26, null)]),
            "nested" => new(id, "Nested and shuffled waits", 84, Gate.Shared,
                [new("writer", 30, 40), new("writer", 14, 16), new("writer", 26, 30)]),
            _ => throw new ArgumentException("Unknown Saturday Export scenario.", nameof(id))
        };
    }

    private static string Clock(int minute) =>
        new TimeOnly(minute / 60, minute % 60).ToString("HH:mm", CultureInfo.InvariantCulture);
    private static string Show(CaptureInterval e) => $"{e.Source} [{e.Start}, {e.End?.ToString() ?? "?"})";

    // Each policy has its own trace. Reserve a call before reading, even for a missing value.
    internal sealed class Notebook(string name, CancellationToken token)
    {
        private readonly List<string> trace = [];
        public bool HasRoom => trace.Count < ToolLimit;
        public T Read<T>(string reason, Func<T> get, Func<T, string> display)
        {
            token.ThrowIfCancellationRequested();
            if (!HasRoom) throw new InvalidOperationException("Read budget exhausted.");
            trace.Add(reason);
            T value = get();
            token.ThrowIfCancellationRequested();
            trace[^1] += " → " + display(value);
            return value;
        }
        public AgentResult Stop(string reason) => new(name, trace.Count, trace.ToArray(), reason);
    }

    private static (AgentResult Agent, int Start, int Runtime, int Baseline) Timing(Evidence e, CancellationToken ct)
    {
        var log = new Notebook("Timing", ct);
        int start = log.Read("Actual start", () => e.Started, Clock);
        int finish = log.Read("Actual finish", () => e.Started + e.Runtime, Clock);
        int normal = log.Read("Required work from the baseline trace", () => e.Baseline, n => $"{n} min");
        int duration = finish - start;
        string result = "No excess runtime.";
        if (duration > normal)
        {
            int schedule = log.Read("Rule out a late start", () => e.Scheduled, Clock);
            result = $"Start offset {start - schedule} min. Runtime exceeded baseline by {duration - normal} min.";
        }
        return (log.Stop(result), start, duration, normal);
    }

    internal static (AgentResult Agent, int? Head) TraceChain(Notebook log, int direct,
        IReadOnlyDictionary<int, int?> owners)
    {
        HashSet<int> seen = [];
        int owner = direct;
        while (log.HasRoom)
        {
            if (!seen.Add(owner)) return (log.Stop("Cycle in the capture. Head unresolved."), null);
            var step = log.Read($"Follow session {owner}",
                () => (Found: owners.TryGetValue(owner, out int? next), Next: next),
                row => !row.Found ? "row missing" : row.Next is int id ? $"waits on {id}" : "no upstream blocker");
            if (!step.Found) return (log.Stop("Incomplete chain. Head unresolved."), null);
            if (step.Next is not int nextOwner)
                return (log.Stop($"Head blocker {owner}. Count the export wait once."), owner);
            owner = nextOwner;
        }
        return (log.Stop("Read budget reached. Head unresolved."), null);
    }

    private static (AgentResult Agent, CaptureInterval Wait, int? Head) Locks(Evidence e, CancellationToken ct)
    {
        var log = new Notebook("Locks", ct);
        var wait = log.Read("Check blocking on required work (no catch-up)", () => e.Lock, Show);
        if (wait.End is null || wait.End - wait.Start < 5)
            return (log.Stop("No confirmed wait of at least five minutes."), wait, null);
        int direct = log.Read("Find direct owner", () => e.DirectOwner, id => $"session {id}");
        var chain = TraceChain(log, direct, e.Owners);
        return (chain.Agent, wait, chain.Head);
    }

    private static AgentResult Plan(Evidence e, CancellationToken ct, Func<string> search)
    {
        var log = new Notebook("Plan", ct);
        bool changed = log.Read("Compare completed plan", () => e.PlanChanged, b => b ? "changed" : "unchanged");
        int reads = log.Read("Check completed reads", () => e.Reads, n => n.ToString("N0", CultureInfo.InvariantCulture));
        int baseline = log.Read("Compare usual reads", () => e.NormalReads, n => n.ToString("N0", CultureInfo.InvariantCulture));
        if (changed || reads != baseline)
        {
            log.Read("Look for earlier advice", search, text => text);
            return log.Stop("Review the plan before attributing a delay.");
        }
        return log.Stop("No plan regression in this snapshot.");
    }

    private static AgentResult Load(Evidence e, CancellationToken ct)
    {
        var log = new Notebook("Load order", ct);
        int finish = log.Read("Find load completion", () => e.LoadFinished, Clock);
        int stats = log.Read("Locate statistics update", () => e.StatsUpdated, Clock);
        if (stats >= finish) return log.Stop("Statistics followed the load.");
        bool changed = log.Read("Check for plan change", () => e.PlanChanged, b => b ? "changed" : "unchanged");
        return log.Stop(changed ? "Review the early update." : "Early update alone proves no delay.");
    }

    private static AgentResult Recall(Evidence e, CancellationToken ct, Func<string> search)
    {
        var log = new Notebook("Institutional Memory", ct);
        string advice = log.Read("search_reviewed_lessons", search, text => text);
        if (string.IsNullOrWhiteSpace(advice)) return log.Stop("No reviewed advice.");
        var writes = log.Read("Cross-check writer events", () => e.Writes, a => $"{a.Length} recorded");
        if (writes.Any(w => w.End is null)) return log.Stop("A lesson cannot supply a missing timestamp.");
        Gate gate = log.Read("Check dependency evidence", () => e.Gate, g => g.ToString());
        return log.Stop(gate == Gate.Unknown
            ? "A lesson cannot prove a dependency." : "Advice only. Replay this run before assigning delay.");
    }

    private static (AgentResult Agent, CaptureInterval[] Writes, Gate Gate, int? SideWork) IO(Evidence e, CancellationToken ct)
    {
        var log = new Notebook("I/O & Storage", ct);
        var writes = log.Read("Read file writer trace", () => e.Writes, a => string.Join(", ", a.Select(Show)));
        if (writes.Length == 0 || writes.Any(w => w.End is null))
            return (log.Stop("Incomplete trace. Obtain the missing writer evidence."), writes, Gate.Unknown, null);
        Gate gate = log.Read("What must finish before delivery?", () => e.Gate, g => g.ToString());
        if (gate == Gate.Unknown)
            return (log.Stop("Dependency missing. Coverage alone cannot prove delay."), writes, gate, null);
        if (gate == Gate.Shared)
            return (log.Stop("Both stalls pause the same progress gate. Merge them."), writes, gate, null);
        int sideWork = log.Read("Compare independent writer baseline", () => e.WriterWork, n => $"{n} min");
        return (log.Stop("Check when the staged file closed and when the totals query passed. Release needs both."), writes, gate, sideWork);
    }

    public static async Task<Report> Run(string scenario, CancellationToken token = default)
        => await RunWithin(scenario, Deadline, token);

    // The test harness can supply a shorter clock without delaying any tool in the live lab.
    internal static async Task<Report> RunWithin(string scenario, TimeSpan allowance, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return await RunSnapshot(Snapshot(scenario), Memory.Search, allowance, token);
    }

    // The SQL lab supplies the exact saved evidence and one reviewed lookup result.
    // The synthetic demo continues to supply its original fixed read-only lookup.
    internal static async Task<Report> RunSnapshot(Evidence e, Func<string> search, TimeSpan allowance, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        long started = Stopwatch.GetTimestamp();
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(allowance);
        var ct = timer.Token;
        Task<T> Start<T>(Func<Evidence, CancellationToken, T> policy) => Task.Run(() => policy(e, ct), ct);
        var timing = Start(Timing);
        var locks = Start(Locks);
        var plan = Start((capture, cancel) => Plan(capture, cancel, search));
        var load = Start(Load);
        var memory = Start((capture, cancel) => Recall(capture, cancel, search));
        var io = Start(IO);
        try
        {
            await Task.WhenAll(timing, locks, plan, load, memory, io).WaitAsync(ct);
            ct.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested && ct.IsCancellationRequested)
        {
            throw new TimeoutException("Investigation deadline expired. No delay assigned.");
        }
        if (Stopwatch.GetElapsedTime(started) >= allowance)
            throw new TimeoutException("Investigation deadline expired. No delay assigned.");

        var time = await timing;
        var chain = await locks;
        var output = await io;
        AgentResult[] agents = [time.Agent, chain.Agent, await plan, await load, await memory, output.Agent];
        CaptureInterval[] all = [chain.Wait, .. output.Writes];
        int runtime = time.Runtime, extra = runtime - time.Baseline;
        SpanMinutes[] Closed(IEnumerable<CaptureInterval> intervals) =>
            Clip(intervals.Where(w => w.End.HasValue)
                .Select(w => new SpanMinutes(w.Start, w.End!.Value)), runtime).ToArray();
        var known = Closed(all);
        var merged = Merge(known, runtime);
        int raw = known.Sum(w => w.End - w.Start);
        int covered = merged.Sum(w => w.End - w.Start);
        var lockSpans = Closed([chain.Wait]);
        int lockMinutes = lockSpans.Sum(w => w.End - w.Start);
        bool complete = output.Writes.Length > 0 && output.Writes.All(w => w.End.HasValue);
        var writer = Merge(Closed(output.Writes), runtime);
        int? writerMinutes = complete ? writer.Sum(w => w.End - w.Start) : null;

        // The fixture confirms that the main path stopped for the lock. Ask how much
        // later delivery became when we hold that lock fixed and add the writer pauses.
        int lockOnly = FinishAfter(time.Baseline, lockSpans);
        int? producerFinish = null, writerFinish = null, impact = null;
        string verdict, next;
        if (output.Gate == Gate.Shared)
        {
            int finish = FinishAfter(time.Baseline, merged);
            impact = finish - lockOnly;
            verdict = $"The shared gate lost {covered} minutes. The writer added {impact} after overlap.";
            int withoutLock = FinishAfter(time.Baseline, writer);
            next = "The query feeds the writer. Either stall pauses this stage. No catch-up. " +
                $"Fix only the lock: {Clock(time.Start + withoutLock)}. Fix only the writer: {Clock(time.Start + lockOnly)}.";
        }
        else if (output.SideWork is int side)
        {
            producerFinish = lockOnly;
            writerFinish = FinishAfter(side, writer);
            impact = Math.Max(lockOnly, writerFinish.Value) - Math.Max(lockOnly, side);
            verdict = $"File closed at {Clock(time.Start + writerFinish.Value)}. Totals verified at {Clock(time.Start + lockOnly)}. The writer added {impact} minutes to delivery.";
            int withoutLock = Math.Max(time.Baseline, writerFinish.Value);
            next = "The writer reads staged rows. A separate query checks the load totals. Release waits for both. " +
                $"Fix only the lock: {Clock(time.Start + withoutLock)}. Fix only the writer: {Clock(time.Start + Math.Max(lockOnly, side))}.";
        }
        else if (complete)
        {
            verdict = $"The waits cover {covered} minutes. Required work and blocking rule out release before {Clock(time.Start + lockOnly)}. Savings from either fix are unknown.";
            next = "The query is required. Capture the writer handoff, both finish times and the release event before assigning the remaining delay.";
        }
        else
        {
            verdict = "The writer trace has no end time. Only the lock on required work is verified. Savings from either fix are unknown.";
            next = "Capture the writer end event for this run. Never substitute the export finish.";
        }

        int explained = lockOnly - time.Baseline + (impact ?? 0);
        if (explained > extra || impact < 0)
            throw new InvalidOperationException("The replay contradicts the observed runtime. Review the evidence.");
        return new(e.Id, e.Title, Clock(time.Start), Clock(time.Start + runtime), time.Baseline, runtime,
            extra, raw, raw - covered, covered, lockMinutes, writerMinutes, impact, explained, extra - explained,
            chain.Head, all, merged, agents, verdict, next, producerFinish, writerFinish);
    }
}
