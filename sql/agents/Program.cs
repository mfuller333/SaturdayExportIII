using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;

try
{
    if (args.Length == 0) throw new ArgumentException();
    var raw = Environment.GetEnvironmentVariable("III_SQL");
    if (string.IsNullOrWhiteSpace(raw))
        throw new InvalidOperationException("Set III_SQL for a dedicated SaturdayExportIII lab database. No offline fallback.");
    var cs = new SqlConnectionStringBuilder(raw);
    if (!cs.InitialCatalog.Equals("SaturdayExportIII",StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Select Database=SaturdayExportIII only.");
    using var db = new SqlConnection(cs.ConnectionString);
    await db.OpenAsync();
    using var version = new SqlCommand("SELECT CONVERT(int,SERVERPROPERTY('ProductMajorVersion')) WHERE DB_NAME()=N'SaturdayExportIII'",db);
    if (version.ExecuteScalar() is not 17) throw new InvalidOperationException("Use a dedicated SQL Server 2025 lab.");
    var lab = new Lab(db);
    static long Id(string text) => long.TryParse(text,out long id) && id>0 ? id : throw new ArgumentException();
    static void Print(RunResult result) => Console.WriteLine(JsonSerializer.Serialize(result,Lab.Json));
    switch (args)
    {
        case ["init"]: lab.Initialize(); Console.WriteLine("SQL Server 2025 lab ready."); break;
        case ["test"]: await SqlTests.Run(lab); break;
        case ["run",var key]: Print(await lab.Run(key)); break;
        case ["investigate",var evidence]: Print(await lab.Investigate(Id(evidence))); break;
        case ["propose",var from,var note]: Console.WriteLine(await lab.Propose(Id(from),note)); break;
        case ["lessons"]: Console.WriteLine(lab.Lessons()); break;
        case ["approve",var id]: lab.Review(Id(id),true); Console.WriteLine("approved"); break;
        case ["retire",var id]: lab.Review(Id(id),false); Console.WriteLine("retired"); break;
        case ["history"]: Console.WriteLine(lab.History()); break;
        case ["show",var run]: Console.WriteLine(lab.Show(Id(run))); break;
        default: throw new ArgumentException();
    }
    return 0;
}
catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
{
    Console.Error.WriteLine("Local Ollama request failed. Start Ollama and pull qwen3-embedding:0.6b. No fallback.");
}
catch (SqlException e)
{
    Console.Error.WriteLine($"SQL error {e.Number} on line {e.LineNumber}. Check the lab database, schema and permissions.");
}
catch (ArgumentException)
{
    Console.Error.WriteLine("Use init, test, run shared|parallel|unknown|gap|nested, investigate ID, propose ID TEXT, lessons, approve ID, retire ID, history, show ID.");
}
catch (Exception e)
{
    Console.Error.WriteLine(e is InvalidOperationException or TimeoutException ? e.Message : e.GetType().Name);
}
return 1;

internal sealed record RunResult(long RunId,long EvidenceId,long? LessonId,double? Similarity,double? EvidenceSimilarity,string EmbeddingModel,int EmbeddingDimensions,Report Report);

internal sealed class Lab(SqlConnection db)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties=false, RespectRequiredConstructorParameters=true,
        RespectNullableAnnotations=true, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        NumberHandling=JsonNumberHandling.Strict, Converters={ new JsonStringEnumConverter<Investigation.Gate>() }
    };

    static string Embedded(string name)
    {
        using var reader=new StreamReader(typeof(Lab).Assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    SqlCommand Command(string text,params object?[] values)
    {
        var cmd=new SqlCommand(text,db){CommandTimeout=15};
        for(int i=0;i<values.Length;i++) cmd.Parameters.AddWithValue("@p"+i,values[i]??DBNull.Value);
        return cmd;
    }

    object Scalar(string text,params object?[] values)
    {
        using var cmd=Command(text,values);
        return cmd.ExecuteScalar() ?? throw new InvalidOperationException("No such row or review transition.");
    }

    public void Initialize()
    {
        using var cmd=Command(Embedded("Setup.sql"));
        cmd.ExecuteNonQuery();
    }

    // This independent compatibility check is separate from the text embedding.
    internal static int[] Features(Investigation.Evidence e)
    {
        bool overlap=e.Lock.End is int finish && e.Writes.Any(w =>
            w.End is int end && Math.Max(w.Start,e.Lock.Start)<Math.Min(end,finish));
        return [
            1, e.Lock.End.HasValue ? 1 : 0,
            e.Writes.Length>0 && e.Writes.All(w=>w.End.HasValue) ? 1 : 0,
            overlap ? 1 : 0, e.Gate==Investigation.Gate.Shared ? 1 : 0,
            e.Gate==Investigation.Gate.Parallel ? 1 : 0
        ];
    }

    public async Task<RunResult> Run(string scenario)
    {
        var e=Investigation.Snapshot(scenario);
        var vector=await Embeddings.Generate(scenario);
        var id=(long)Scalar("""
            INSERT iii.Evidence(Scenario,SnapshotJson,Features,EmbeddingModel,Embedding)
            OUTPUT inserted.EvidenceId VALUES(@p0,@p1,CAST(@p2 AS vector(6)),@p3,CAST(@p4 AS vector(1024)))
            """,e.Id,JsonSerializer.Serialize(e,Json),JsonSerializer.Serialize(Features(e)),Embeddings.Model,vector);
        return await Investigate(id);
    }

    internal sealed record Match(Investigation.Evidence Evidence,long? LessonId,string Advice,
        double? Similarity,double? EvidenceSimilarity);

    internal async Task<Match> Retrieve(long id)
    {
        using var cmd=Command("""
            SELECT e.SnapshotJson, hit.LessonId, hit.Advice, hit.Similarity, hit.EvidenceSimilarity
            FROM iii.Evidence e OUTER APPLY (
                SELECT TOP (1) l.LessonId,l.Advice,
                    1.0 - VECTOR_DISTANCE('cosine', l.Embedding, e.Embedding) AS Similarity,
                    1.0 - VECTOR_DISTANCE('cosine', x.Features, e.Features) AS EvidenceSimilarity
                FROM iii.Lesson l JOIN iii.Evidence x ON x.EvidenceId=l.EvidenceId
                WHERE l.ReviewState='approved' AND l.EmbeddingModel=e.EmbeddingModel
                  AND 1.0 - VECTOR_DISTANCE('cosine',x.Features,e.Features)>=0.95
                ORDER BY Similarity DESC,l.LessonId DESC
            ) hit WHERE e.EvidenceId=@p0 AND e.EmbeddingModel=@p1
            """,id,Embeddings.Model);
        using var rows=await cmd.ExecuteReaderAsync();
        if (!await rows.ReadAsync()) throw new InvalidOperationException("Evidence ID or embedding model not found.");
        var evidence=JsonSerializer.Deserialize<Investigation.Evidence>(rows.GetString(0),Json)
            ?? throw new InvalidOperationException("No evidence.");
        if (rows.IsDBNull(1)) return new(evidence,null,"",null,null);
        return new(evidence,rows.GetInt64(1),rows.GetString(2),Convert.ToDouble(rows.GetValue(3)),Convert.ToDouble(rows.GetValue(4)));
    }

    public async Task<RunResult> Investigate(long id)
    {
        var match=await Retrieve(id);
        string Search() => match.LessonId is null ? "" : FormattableString.Invariant(
            $"Lesson {match.LessonId}, {Embeddings.Model} ({Embeddings.Dimensions} dimensions), cosine {match.Similarity:F6}, evidence {match.EvidenceSimilarity:F6}. {match.Advice}");

        // No SQL locks, network I/O or pending writes across the six concurrent reads.
        var report=await Investigation.RunSnapshot(match.Evidence,Search,Investigation.Deadline,default);
        var run=(long)Scalar("""
            INSERT iii.Investigation(EvidenceId,LessonId,Similarity,EvidenceSimilarity,WriterImpact,Unexplained,ReportJson)
            OUTPUT inserted.RunId VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)
            """,id,match.LessonId,match.Similarity,match.EvidenceSimilarity,report.WriterImpact,report.Unexplained,
            JsonSerializer.Serialize(report,Json));
        return new(run,id,match.LessonId,match.Similarity,match.EvidenceSimilarity,Embeddings.Model,Embeddings.Dimensions,report);
    }

    public async Task<long> Propose(long evidenceId,string advice)
    {
        if (string.IsNullOrWhiteSpace(advice) || advice.Length>1000 || advice.Any(char.IsControl))
            throw new InvalidOperationException("Supply one line of diagnostic advice, up to 1000 characters.");
        string scenario=(string)Scalar("SELECT Scenario FROM iii.Evidence WHERE EvidenceId=@p0 AND EmbeddingModel=@p1",
            evidenceId,Embeddings.Model);
        var vector=await Embeddings.Generate(scenario);
        return (long)Scalar("""
            INSERT iii.Lesson(EvidenceId,Advice,EmbeddingModel,Embedding)
            OUTPUT inserted.LessonId VALUES(@p0,@p1,@p2,CAST(@p3 AS vector(1024)))
            """,evidenceId,advice,Embeddings.Model,vector);
    }

    public void Review(long id,bool approve) => Scalar(approve ? """
        UPDATE iii.Lesson SET ReviewState='approved',ApprovedBy=ORIGINAL_LOGIN(),ApprovedAt=SYSUTCDATETIME()
        OUTPUT inserted.LessonId WHERE LessonId=@p0 AND ReviewState='pending'
        """ : """
        UPDATE iii.Lesson SET ReviewState='retired',RetiredBy=ORIGINAL_LOGIN(),RetiredAt=SYSUTCDATETIME()
        OUTPUT inserted.LessonId WHERE LessonId=@p0 AND ReviewState='approved'
        """,id);

    public string Lessons() => (string)Scalar("""
        SELECT ISNULL(CONVERT(nvarchar(max), (SELECT LessonId,EvidenceId,Advice,EmbeddingModel,ReviewState,ProposedBy,ProposedAt,ApprovedBy,ApprovedAt,RetiredBy,RetiredAt FROM iii.Lesson ORDER BY LessonId DESC FOR JSON PATH)), N'[]')
        """);

    public string Show(long id) => (string)Scalar("SELECT ReportJson FROM iii.Investigation WHERE RunId=@p0",id);

    public string History() => (string)Scalar("""
        SELECT ISNULL(CONVERT(nvarchar(max), (SELECT TOP (100) i.RunId AS runId,i.EvidenceId AS evidenceId,e.Scenario AS scenario,
                       i.LessonId AS lessonId,i.Similarity AS similarity,i.EvidenceSimilarity AS evidenceSimilarity,
                       e.EmbeddingModel AS embeddingModel,1024 AS embeddingDimensions,i.WriterImpact AS writerImpact,
                       i.Unexplained AS unexplained,i.SavedAt AS savedAt
                FROM iii.Investigation AS i JOIN iii.Evidence AS e ON e.EvidenceId=i.EvidenceId
                ORDER BY i.RunId DESC FOR JSON PATH,INCLUDE_NULL_VALUES)), N'[]')
        """);

    // Run the existing independent SQL reference, including its invalid interval cases.
    public Dictionary<string,(int,int,int)> Timeline()
    {
        using var cmd=Command(Embedded("Timeline.sql"));
        using var rows=cmd.ExecuteReader();
        var results=new Dictionary<string,(int,int,int)>();
        while(rows.Read()) results.Add(rows.GetString(0),(rows.GetInt32(6),rows.GetInt32(7),rows.GetInt32(8)));
        return results;
    }
}
