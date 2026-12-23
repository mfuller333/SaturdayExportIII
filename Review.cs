using System.Diagnostics;
using System.Text.Json;

// A dry run on frozen synthetic evidence. This code has no connection to SQL Server.
public static class Review
{
    private sealed record Sample(string Instance, int Session, DateTimeOffset Login,
        long Transaction, DateTimeOffset Captured, int? LogMiB);
    private enum Decision { Pending, IdentityChanged, Stale, Escalate, ApprovedPreview }
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
    private const int EscalateAtMiB = 1024;
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 5, 17, 0, TimeSpan.Zero);
    private static readonly Sample Original = new("LAB01", 208, Start.AddHours(-1), 8801, Start, 8);

    private static Decision Decide(Sample old, Sample fresh, DateTimeOffset now, bool approved)
    {
        if (old.Instance != fresh.Instance || old.Session != fresh.Session ||
            old.Login != fresh.Login || old.Transaction != fresh.Transaction)
            return Decision.IdentityChanged;
        if (old.Captured > fresh.Captured || fresh.Captured > now || now - old.Captured > Lifetime)
            return Decision.Stale;
        if (old.LogMiB is null or < 0 or >= EscalateAtMiB ||
            fresh.LogMiB is null or < 0 or >= EscalateAtMiB)
            return Decision.Escalate;
        return approved ? Decision.ApprovedPreview : Decision.Pending;
    }

    private static void Record(TextWriter output, Sample reviewed, DateTimeOffset at, Decision result) =>
        output.WriteLine(JsonSerializer.Serialize(new
        {
            recordedUtc = DateTimeOffset.UtcNow, sample = "head-208", synthetic = true,
            action = "preview-metadata-v1", decision = result.ToString(),
            approved = result == Decision.ApprovedPreview, simulatedReviewUtc = at, reviewed
        }));

    public static void Demo()
    {
        Console.WriteLine("Dry run only. No SQL connection. No command will execute.");
        var current = Original with { Captured = Start.AddSeconds(1) };
        foreach (var (label, change) in new[]
        {
            ("208 reused", current with { Login = Start.AddSeconds(1) }),
            ("Transaction changed", current with { Transaction = 8802 }),
            ("1 GiB of transaction log", current with { LogMiB = 1024 })
        })
            Console.WriteLine($"{label} -> {Decide(Original, change, current.Captured, true)}");
        Console.WriteLine($"31 seconds later -> {Decide(Original, current, Start.AddSeconds(31), true)}");

        Console.WriteLine("Review LAB01 / session 208 / login 04:17 UTC / transaction 8801 / 8 MiB.");
        Console.WriteLine("Proposed action: display a read-only metadata query. Decision goes to local history.");
        var watch = Stopwatch.StartNew();
        bool approved = false;
        if (!Console.IsInputRedirected)
        {
            Console.Write("Type APPROVE within 30 seconds to preview, or press Enter to skip: ");
            approved = Console.ReadLine() == "APPROVE";
        }

        var now = Start + watch.Elapsed;
        var recheck = Original with { Captured = now };
        var verdict = Decide(Original, recheck, now, approved);
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!Path.IsPathFullyQualified(root)) throw new IOException("No local application data directory.");
        string folder = Path.Combine(root, "SaturdayExportIII");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "review.jsonl");
        using (var log = new StreamWriter(path, append: true)) Record(log, recheck, now, verdict);
        Console.WriteLine($"{verdict} | {path}");
        if (verdict == Decision.ApprovedPreview)
            Console.WriteLine("""
                -- Synthetic LAB01 metadata preview. No statement runs in this lab.
                SELECT s.session_id, s.login_time, t.transaction_id
                FROM sys.dm_exec_sessions AS s
                JOIN sys.dm_tran_session_transactions AS t ON t.session_id = s.session_id
                WHERE s.session_id = 208 AND t.transaction_id = 8801
                  AND s.login_time = '2026-12-19T04:17:00';
                """);
    }

    internal static void Test()
    {
        void Check(Sample sample, Decision expected, bool approved = true, int elapsed = 3)
        {
            if (Decide(Original, sample, Start.AddSeconds(elapsed), approved) != expected)
                throw new InvalidOperationException($"Review gate missed {expected}.");
        }
        var fresh = Original with { Captured = Start.AddSeconds(2) };
        Check(fresh, Decision.Pending, false);
        Check(fresh, Decision.ApprovedPreview, elapsed: 30);
        Check(fresh, Decision.Stale, elapsed: 31);
        Check(fresh, Decision.Stale, elapsed: 1);
        Check(fresh with { Captured = Start.AddSeconds(-1) }, Decision.Stale);
        Check(fresh with { Instance = "LAB02" }, Decision.IdentityChanged);
        Check(fresh with { Session = 317 }, Decision.IdentityChanged);
        Check(fresh with { Login = Start }, Decision.IdentityChanged);
        Check(fresh with { Transaction = 8802 }, Decision.IdentityChanged);
        Check(fresh with { LogMiB = 1023 }, Decision.ApprovedPreview);
        Check(fresh with { LogMiB = 1024 }, Decision.Escalate);
        Check(fresh with { LogMiB = null }, Decision.Escalate);
        using var log = new StringWriter();
        Record(log, fresh, fresh.Captured, Decision.IdentityChanged);
        if (JsonElement.Parse(log.ToString()).GetProperty("approved").GetBoolean())
            throw new InvalidOperationException("A refused review appeared as approved.");
    }
}
