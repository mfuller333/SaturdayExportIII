using System.Text.Json;

// Opt-in integration test against a dedicated, empty SQL Server 2025 lab.
internal static class SqlTests
{
    public static async Task Run(Lab lab)
    {
        static void Require(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("Failed: " + name);
            Console.WriteLine("PASS " + name);
        }
        if (lab.History() != "[]")
            throw new InvalidOperationException("Use a newly initialized, empty SaturdayExportIII test database.");

        var totals = lab.Timeline();
        Require(totals.Count == 5, "Independent T-SQL interval and dependency checks");
        const string advice = "Check the dependency before assigning the writer delay.";
        var original = await lab.Run("shared");
        Require(original.LessonId is null && original.Report.WriterImpact == 12, "No implicit lesson from the demo");
        var id = await lab.Propose(original.EvidenceId, advice);
        var pending = await lab.Investigate(original.EvidenceId);
        Require(pending.LessonId is null && pending.Report.Agents.Single(a => a.Name == "Institutional Memory").Stop=="No reviewed advice.",
            "A proposed lesson stays out of search");
        lab.Review(id, true);
        var approved = await lab.Investigate(original.EvidenceId);
        Require(approved.LessonId == id && approved.Similarity is > 0.999 and < 1.0001 && approved.EvidenceSimilarity is > 0.99999 &&
            approved.Report.Agents.Single(a => a.Name == "Institutional Memory").Trace.Any(t => t.Contains(advice)),
            "SQL retrieves the approved 1024-dimensional Ollama lesson with near-unit cosine similarity");

        var independent = await lab.Run("parallel");
        var unknown = await lab.Run("unknown");
        var gap = await lab.Run("gap");
        var nested = await lab.Run("nested");
        Require(independent.Report is { WriterFinish: 52, ProducerFinish: 72, WriterImpact: 0, Finish: "06:12" }
            && independent.LessonId is null,
            "Staged file closes at 05:52. The totals query gates release at 06:12. No shared lesson transfers.");
        Require(unknown.Report.Unexplained == 12 && gap.Report.Unexplained == 12 &&
            unknown.LessonId is null && gap.LessonId is null, "A shared-gate lesson cannot fill either evidence gap");
        Require(nested.Report.WriterImpact == 12 && nested.LessonId == id, "Retrieve the reviewed lesson for nested shared waits");
        foreach (var run in new[]{approved,independent,unknown,gap,nested})
        {
            var r = run.Report;
            Require(r.Agents.Select(a=>a.Name).Distinct().Count()==6 && r.Agents.All(a=>a.Calls is >=1 and <=6)
                && r.HeadBlocker==208 && totals[r.Scenario] == (r.Covered, r.Explained, r.Unexplained),
                $"{r.Scenario}: six bounded agents and SQL/C# clock agreement");
        }

        Require(nested.Similarity is > -1 and < 0.99999 && nested.EvidenceSimilarity is > 0.99999,
            "Different descriptions have distinct semantic scores even when both evidence vectors match");
        var second = await lab.Propose(nested.EvidenceId,"Sort nested waits before merging adjacent spans.");
        lab.Review(second,true);
        Require((await lab.Retrieve(original.EvidenceId)).LessonId==id && (await lab.Retrieve(nested.EvidenceId)).LessonId==second,
            "SQL semantic ranking picks the right lesson from two compatible approved candidates");
        lab.Review(second,false);
        lab.Review(id,false);
        var retired = await lab.Investigate(original.EvidenceId);
        Require(retired.LessonId is null && lab.Show(approved.RunId).Contains(advice), "Retirement affects future retrieval only");
        using var history=JsonDocument.Parse(lab.History());
        Require(history.RootElement.GetArrayLength()==8,"Eight durable reports");
    }
}
