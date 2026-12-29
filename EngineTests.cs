public static class EngineTests
{
    public static async Task Run()
    {
        int passed = 0;
        void Check(bool result, string name)
        {
            if (!result) throw new InvalidOperationException($"Engine check failed: {name}");
            passed++;
        }

        static bool Throws<T>(Action run) where T : Exception
        {
            try { run(); return false; }
            catch (T) { return true; }
        }

        static async Task<bool> Rejects<T>(Func<Task> run) where T : Exception
        {
            try { await run(); return false; }
            catch (T) { return true; }
        }

        var all = await Task.WhenAll(Investigation.Cases.Select(id => Investigation.Run(id)));
        var reports = all.ToDictionary(r => r.Scenario);
        var shared = reports["shared"];
        var parallel = reports["parallel"];
        var unknown = reports["unknown"];
        var gap = reports["gap"];
        var nested = reports["nested"];
        Check(shared is { Runtime: 84, Finish: "06:24", Raw: 32, Overlap: 2, Covered: 30,
            WriterMinutes: 14, WriterImpact: 12, Explained: 30, Unexplained: 0 }, "common progress gate");
        Check(shared.Intervals.SequenceEqual(parallel.Intervals) && shared.Intervals.SequenceEqual(unknown.Intervals),
            "three different dependency traces use identical waits");
        Check(parallel is { Runtime: 72, Finish: "06:12", ProducerFinish: 72, WriterFinish: 52,
            WriterImpact: 0, Explained: 18, Unexplained: 0, Covered: 30 }, "side branch finishes early");
        // A closed file cannot ship until the independent totals check passes.
        Check(parallel.Next.Contains("staged", StringComparison.OrdinalIgnoreCase)
            && parallel.Next.Contains("totals", StringComparison.OrdinalIgnoreCase),
            "explain why the writer can finish before the query");
        Check(shared.Next.Contains("lock: 06:08") && shared.Next.Contains("writer: 06:12")
            && parallel.Next.Contains("lock: 05:54") && parallel.Next.Contains("writer: 06:12"),
            "the lock wins each one-fix comparison");
        Check(unknown.Verdict.Contains("before 06:12") && unknown.Verdict.Contains("unknown")
            && !unknown.Next.Contains("Fix only") && !gap.Next.Contains("Fix only"),
            "a lower bound on release cannot predict savings without writer evidence");
        var staged = Investigation.Snapshot("parallel");
        Task<Report> Replay(Investigation.Evidence sample) =>
            Investigation.RunSnapshot(sample, Memory.Search, Investigation.Deadline, CancellationToken.None);
        var fast = await Replay(staged with { Writes = [new("writer", 26, 26)] });
        Check(fast is { WriterFinish: 38, ProducerFinish: 72, Finish: "06:12", WriterImpact: 0 },
            "closing the file 14 minutes earlier still leaves a 34-minute hold");
        var late = staged with { Writes = [new("writer", 26, 66)] };
        Check(await Rejects<InvalidOperationException>(() => Replay(late)),
            "the old release time cannot precede the new file close");
        var slow = await Replay(late with { Runtime = 78 });
        Check(slow is { WriterFinish: 78, ProducerFinish: 72, Finish: "06:18",
            WriterImpact: 6, Explained: 24, Unexplained: 0 }, "late writer changes the delivery path");
        Check(unknown is { Covered: 30, Extra: 30, WriterMinutes: 14, WriterImpact: null,
            Explained: 18, Unexplained: 12 }, "matching totals cannot establish causality");
        Check(gap is { Covered: 18, WriterMinutes: null, WriterImpact: null, Unexplained: 12 }
            && gap.Intervals.Any(e => e.End is null), "an open interval is neither a zero nor a full-run wait");
        Check(nested is { Raw: 34, Overlap: 4, Covered: 30, WriterMinutes: 16, WriterImpact: 12 }
            && nested.Merged.SequenceEqual([new SpanMinutes(10, 40)]), "shuffled, nested and adjacent waits");
        foreach (var r in all)
        {
            Check(r is { Start: "05:00", Baseline: 54, HeadBlocker: 208, LockMinutes: 18 },
                $"{r.Scenario} retains the Part II chain");
            Check(r.Raw == r.Covered + r.Overlap && r.Explained + r.Unexplained == r.Extra
                && r.Extra == r.Runtime - r.Baseline && r.Explained <= r.Covered, $"{r.Scenario} accounting");
            Check(r.Agents.Select(a => a.Name).SequenceEqual(
                    ["Timing", "Locks", "Plan", "Load order", "Institutional Memory", "I/O & Storage"])
                && r.Agents.All(a => a.Calls is > 0 and <= 6 && a.Trace.Length == a.Calls && a.Stop.Length > 0),
                $"{r.Scenario} bounded investigations");
        }

        static SpanMinutes[] Union(params SpanMinutes[] input) => Investigation.Merge(input, 84);
        Check(Union().Length == 0, "empty waits");
        Check(Union(new(10, 28), new(10, 28), new(12, 18), new(28, 31))
            .SequenceEqual([new SpanMinutes(10, 31)]), "duplicates and touching boundaries");
        Check(Union(new(-7, 3), new(81, 100), new(92, 94), new(-10, -6), new(25, 25))
            .SequenceEqual([new SpanMinutes(0, 3), new SpanMinutes(81, 84)]), "clip both ends and keep a real gap");
        Check(Throws<ArgumentException>(() => Union(new SpanMinutes(28, 10))), "reject reversed timestamps");
        Check(Throws<ArgumentOutOfRangeException>(() => Investigation.Merge([], -1)), "reject negative runtime");
        Check(Investigation.FinishAfter(38, Union(new(38, 50), new(65, 78))) == 38,
            "pauses beginning after useful work cannot extend a finished branch");
        Check(Investigation.FinishAfter(38, Union(new(10, 28), new(50, 60))) == 66,
            "one pause can move useful work into a later pause");

        // Independent minute-by-minute reference implementation for this integer-clock lab.
        var random = new Random(208);
        bool MatchesReference()
        {
            var input = Enumerable.Range(0, random.Next(0, 15)).Select(_ =>
            {
                int start = random.Next(-15, 100);
                return new SpanMinutes(start, start + random.Next(0, 45));
            }).ToArray();
            var merged = Union(input);
            var occupied = Enumerable.Range(0, 84).Where(m => input.Any(w => w.Start <= m && m < w.End));
            var expanded = merged.SelectMany(w => Enumerable.Range(w.Start, w.End - w.Start));
            return expanded.SequenceEqual(occupied) && merged.SequenceEqual(Union(merged));
        }
        Check(Enumerable.Range(0, 500).All(_ => MatchesReference()), "500 reference sweeps");

        var chain = new Dictionary<int, int?> { [142] = 317, [317] = null };
        Investigation.Notebook Log() => new("Locks", CancellationToken.None);
        Check(Investigation.TraceChain(Log(), 142, chain).Head == 317, "follow a different head");
        chain[317] = 142;
        Check(Investigation.TraceChain(Log(), 142, chain).Head is null, "cycle leaves the head open");
        chain.Remove(317);
        Check(Investigation.TraceChain(Log(), 142, chain).Head is null, "missing snapshot leaves the head open");
        var longChain = Enumerable.Range(1, 7).ToDictionary(k => k, k => k == 7 ? null : (int?)(k + 1));
        var log = Log();
        var exhausted = Investigation.TraceChain(log, 1, longChain);
        Check(exhausted.Head is null && exhausted.Agent.Calls == 6, "no invented head at budget cutoff");
        int calls = 0;
        Check(Throws<InvalidOperationException>(() => log.Read("extra", () => ++calls, x => x.ToString()))
            && calls == 0, "seventh tool is refused before execution");
        Check(await Rejects<ArgumentException>(() => Investigation.Run("invalid")), "unknown scenario");
        Check(await Rejects<OperationCanceledException>(() => Investigation.Run("shared", new(true))),
            "caller cancellation");
        Check(await Rejects<TimeoutException>(() => Investigation.RunWithin("shared", TimeSpan.Zero, default)),
            "no combined report after the shared deadline");
        Console.WriteLine($"PASS {passed} engine checks including 500 generated interval sets.");
    }
}
