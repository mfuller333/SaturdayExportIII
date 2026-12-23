using System.Text;
using System.Text.Json;

// Same immutable, synthetic lessons for the in-process agents and the stdio client.
// No credentials, database, memory writes or network connection.
public static class Memory
{
    private const string Tool = "search_reviewed_lessons";
    private const string Protocol = "2025-06-18";
    private enum Phase { New, Negotiated, Ready }

    private static readonly Dictionary<string, string> Approved = new(StringComparer.Ordinal)
    {
        ["overlap"] = "Merge overlapping waits once. Check which task held up the finish before assigning delay.",
        ["identity"] = "Check the instance, session, login time and transaction against a fresh capture before review.",
        ["regression"] = "Replay protected cases. An improved average can hide a newly wrong answer."
    };

    public static string Search() => Approved["overlap"];

    private static readonly object Descriptor = new
    {
        name = Tool,
        description = "Look up one reviewed synthetic diagnostic check by topic. The default topic is overlap.",
        inputSchema = new
        {
            type = "object",
            properties = new
            {
                topic = new { type = "string", @enum = Approved.Keys.ToArray(), @default = "overlap" }
            },
            additionalProperties = false
        },
        annotations = new { readOnlyHint = true, destructiveHint = false, openWorldHint = false }
    };

    public static async Task Serve()
    {
        using var input = Console.OpenStandardInput();
        using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        await Process(input, output);
    }

    // A line larger than the frame is discarded through the next newline.
    internal static async Task Process(Stream input, TextWriter output)
    {
        var phase = Phase.New;
        var frame = new byte[16 * 1024];
        var buffer = new byte[4096];
        var used = 0;
        var oversized = false;
        var options = new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false };

        int count;
        while ((count = await input.ReadAsync(buffer)) > 0)
        {
            for (int i = 0; i < count; i++)
            {
                if (buffer[i] != '\n')
                {
                    if (used < frame.Length) frame[used++] = buffer[i];
                    else oversized = true;
                    continue;
                }

                object? response;
                try
                {
                    response = oversized ? Error(null, -32600, "Limit is 16 KiB per line.")
                        : Dispatch(JsonElement.Parse(frame.AsSpan(0, used), options), ref phase);
                }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException)
                {
                    response = Error(null, -32700, "Invalid JSON.");
                }

                used = 0;
                oversized = false;
                if (response is null) continue;
                await output.WriteLineAsync(JsonSerializer.Serialize(response));
                await output.FlushAsync();
            }
        }
    }

    private static object Error(object? id, int code, string message) =>
        new { jsonrpc = "2.0", id, error = new { code, message } };

    private static JsonElement Field(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement obj, string name) =>
        Field(obj, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    private static object? Dispatch(JsonElement request, ref Phase phase)
    {
        if (Text(request, "jsonrpc") != "2.0" || Text(request, "method") is not string method)
            return Error(null, -32600, "Invalid request.");

        var id = Field(request, "id");
        var p = Field(request, "params");
        bool valid = p.ValueKind is JsonValueKind.Object or JsonValueKind.Undefined;
        if (id.ValueKind == JsonValueKind.Undefined)
        {
            if (valid && method == "notifications/initialized" && phase == Phase.Negotiated)
                phase = Phase.Ready;
            return null; // Notifications never get responses.
        }
        if (id.ValueKind == JsonValueKind.String) _ = id.GetString();
        else if (id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out _))
            return Error(null, -32600, "Use a string or integer ID.");

        object Ok(object result) => new { jsonrpc = "2.0", id, result };
        object Invalid(string reason) => Error(id, -32602, reason);

        if (!valid) return Invalid("Expected an object for params.");
        if (method == "ping") return Ok(new { });
        if (method == "initialize")
        {
            if (phase != Phase.New) return Error(id, -32600, "Already initialized.");
            var client = Field(p, "clientInfo");
            if (string.IsNullOrWhiteSpace(Text(p, "protocolVersion")) ||
                Field(p, "capabilities").ValueKind != JsonValueKind.Object ||
                string.IsNullOrWhiteSpace(Text(client, "name")) ||
                string.IsNullOrWhiteSpace(Text(client, "version")))
                return Invalid("Provide protocolVersion, capabilities and clientInfo with name and version.");
            phase = Phase.Negotiated;
            return Ok(new
            {
                protocolVersion = Protocol,
                capabilities = new { tools = new { listChanged = false } },
                serverInfo = new { name = "saturday-export-iii", version = "1.0.0" }
            });
        }
        if (phase != Phase.Ready) return Error(id, -32002, "Finish initialization first.");
        if (method == "tools/list") return Ok(new { tools = new[] { Descriptor } });
        if (method != "tools/call") return Error(id, -32601, "Method not found.");
        if (Text(p, "name") != Tool) return Invalid("Unknown tool.");

        var args = Field(p, "arguments");
        if (args.ValueKind != JsonValueKind.Undefined &&
            (args.ValueKind != JsonValueKind.Object || args.EnumerateObject().Any(x => x.Name != "topic")))
            return Invalid("Only topic is supported.");
        string? topic = Field(args, "topic").ValueKind == JsonValueKind.Undefined ? "overlap" : Text(args, "topic");
        if (topic is null || !Approved.TryGetValue(topic, out var advice))
            return Invalid("Choose overlap, identity or regression.");
        var data = new { topic, revision = 1, advice };
        return Ok(new
        {
            isError = false,
            structuredContent = data,
            content = new[] { new { type = "text", text = JsonSerializer.Serialize(data) } }
        });
    }
}
