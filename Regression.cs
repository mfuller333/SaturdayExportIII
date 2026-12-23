using System.Text;
using System.Text.Json;

// Part II, cuda/Calibration.cs. Both checks have already passed the evidence gate.
// These four rows are now regression fixtures, never a new independent holdout.
public static class Regression
{
    private record Pair(int Id, decimal ASim, decimal APrior, decimal BSim, decimal BPrior, char Reviewed)
    {
        public char Pick(decimal weight)
        {
            decimal a = (1 - weight) * ASim + weight * APrior;
            decimal b = (1 - weight) * BSim + weight * BPrior;
            return a >= b ? 'A' : 'B';
        }
    }

    private static readonly Pair[] Cases =
    [
        new( 7, .80m, .60m, .76m, .96m, 'B'),
        new( 8, .94m, .87m, .73m, .95m, 'A'),
        new( 9, .89m, .90m, .95m, .70m, 'A'),
        new(10, .92m, .65m, .86m, .95m, 'A')
    ];

    private const decimal Baseline = 0m;
    private const decimal Fitted = .30m;
    private static int Correct(decimal weight) => Cases.Count(c => c.Pick(weight) == c.Reviewed);

    // Fail the proposed change if any previously correct case flips.
    public static void RequireSafe(decimal proposedWeight)
    {
        if (proposedWeight is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(proposedWeight));
        var broken = Cases.Where(c => c.Pick(Baseline) == c.Reviewed && c.Pick(proposedWeight) != c.Reviewed)
                          .Select(c => c.Id).ToArray();
        if (broken.Length > 0)
            throw new InvalidOperationException($"Rejected. Protected case(s) failed: {string.Join(", ", broken)}.");
    }

    public static void Run()
    {
        Console.WriteLine("Case   Baseline   Fitted 30%   Reviewed");
        foreach (var c in Cases)
            Console.WriteLine($"{c.Id,4}{c.Pick(Baseline),9}{c.Pick(Fitted),13}{c.Reviewed,11}");
        Console.WriteLine($"Correct picks improved from {Correct(Baseline)}/4 to {Correct(Fitted)}/4.");
        CheckGate();
        Console.WriteLine("PASS | The release gate rejected 30% because case 10 switched from A to B.");
    }

    private static void CheckGate()
    {
        if (Correct(Baseline) != 2 || Correct(Fitted) != 3 ||
            Cases[^1].Pick(Baseline) != 'A' || Cases[^1].Pick(Fitted) != 'B')
            throw new InvalidOperationException("Part II fixtures changed.");
        RequireSafe(Baseline);
        RequireSafe(.15m);
        try { RequireSafe(Fitted); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("10", StringComparison.Ordinal)) { return; }
        throw new InvalidOperationException("The gate accepted a regression in case 10.");
    }

    public static async Task Test()
    {
        CheckGate();
        Review.Test();
        const string hello = """
            {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}
            """;
        const string ready = """{"jsonrpc":"2.0","method":"notifications/initialized"}""";
        const string search = """
            {"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"search_reviewed_lessons","arguments":{}}}
            """;
        var frames = new[]
        {
            search, hello, ready, """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
            search,
            search.Replace("search_reviewed_lessons", "approve"),
            search.Replace("{}", """{"topic":"not-reviewed"}"""),
            search.Replace("{}", """{"sql":"invalid"}"""),
            search.Replace("{}", """{"topic":null}"""),
            search.Replace("{}", """{"topic":"identity","topic":"overlap"}"""),
            "{", new string('x', 16385),
            search.Replace("{}", """{"topic":"identity"}""")
        };
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\r\n", frames) + "\n"));
        using var output = new StringWriter();
        await Memory.Process(input, output);
        var replies = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => JsonElement.Parse(s)).ToArray();
        int Error(int i) => replies[i].GetProperty("error").GetProperty("code").GetInt32();
        string? Advice(int i) => replies[i].GetProperty("result").GetProperty("structuredContent")
                                           .GetProperty("advice").GetString();
        if (replies.Length != frames.Length - 1 || Error(0) != -32002 ||
            replies[1].GetProperty("result").GetProperty("protocolVersion").GetString() != "2025-06-18" ||
            replies[2].GetProperty("result").GetProperty("tools").GetArrayLength() != 1 ||
            Advice(3) != Memory.Search() || Enumerable.Range(4, 4).Any(i => Error(i) != -32602) ||
            Error(8) != -32700 || Error(9) != -32700 || Error(10) != -32600 ||
            Advice(11)?.StartsWith("Check the instance", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("MCP contract failed.");
        Console.WriteLine("PASS | Case 10 regression, review gate and read-only MCP protocol.");
    }
}
