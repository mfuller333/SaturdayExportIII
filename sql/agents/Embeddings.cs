using System.Net.Http.Json;
using System.Text.Json;

// Only the built-in incident descriptions leave this process, and only for local Ollama.
// Recommendations, review metadata, SQL connection details and stored free text stay out.
internal static class Embeddings
{
    public const string Model = "qwen3-embedding:0.6b";
    public const int Dimensions = 1024;

    static readonly HttpClient Local = new(new HttpClientHandler
    {
        UseProxy=false, AllowAutoRedirect=false, UseCookies=false
    }) { Timeout=TimeSpan.FromSeconds(90), MaxResponseContentBufferSize=256*1024 };

    static string Describe(string scenario) => scenario switch
    {
        "shared" => "One export delivery gate. A query lock from 05:10 to 05:28 overlaps a single buffered writer stall from 05:26 to 05:40.",
        "parallel" => "The writer reads staged rows. A separate totals query must pass before release. Both start at 05:00. The query waits for a lock from 05:10 to 05:28 and the writer stalls from 05:26 to 05:40.",
        "unknown" => "The query is required for delivery. The writer dependency is missing. A query lock from 05:10 to 05:28 overlaps a writer stall from 05:26 to 05:40.",
        "gap" => "One export delivery gate. The query lock runs from 05:10 to 05:28. A file writer stops at 05:26 with no end timestamp.",
        "nested" => "Out-of-order writer spans touch at 05:30. Another pause from 05:14 to 05:16 is nested inside a query lock from 05:10 to 05:28. Both block one delivery gate.",
        _ => throw new InvalidOperationException("Only the five synthetic incidents can be embedded.")
    };

    // A lesson's search key describes the incident it was written for, not the proposed action.
    internal static async Task<string> Generate(string scenario)
    {
        var input=Describe(scenario);
        using var response=await Local.PostAsJsonAsync("http://127.0.0.1:11434/api/embed",
            new {model=Model,input,truncate=false});
        response.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        var root=doc.RootElement;
        if (root.GetProperty("model").GetString()!=Model ||
            root.GetProperty("embeddings") is not {ValueKind: JsonValueKind.Array} items ||
            items.GetArrayLength()!=1 || items[0].GetArrayLength()!=Dimensions)
            throw new InvalidOperationException("Expected one 1,024-dimensional qwen3-embedding:0.6b vector.");
        var vector=items[0].EnumerateArray().Select(x=>x.GetSingle()).ToArray();
        if (vector.Any(x=>!float.IsFinite(x)) || vector.All(x=>x==0))
            throw new InvalidOperationException("Invalid embedding. No fallback will be used.");
        return JsonSerializer.Serialize(vector);
    }
}
