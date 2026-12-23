using System.Globalization;
using System.Text.Json;
using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

internal static class Program
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static async Task<int> Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case [] or ["serve"]:
                    await using (var app = Server(8766))
                    {
                        await app.StartAsync();
                        Console.WriteLine("Saturday Export III | http://127.0.0.1:8766/ | Ctrl+C to stop");
                        await app.WaitForShutdownAsync();
                    }
                    break;
                case ["run"]: foreach (var key in Investigation.Cases) Print(await Investigation.Run(key)); break;
                case ["run", var key]: Print(await Investigation.Run(key)); break;
                case ["test"]:
                    await EngineTests.Run();
                    await Regression.Test();
                    Budget.Test();
                    await CheckHttp(false);
                    break;
                case ["benchmark"]: await CheckHttp(true); break;
                case ["review"]: Review.Demo(); break;
                case ["mcp"]: await Memory.Serve(); break;
                case ["regression"]: Regression.Run(); break;
                case ["gate", var weight]:
                    Regression.RequireSafe(decimal.Parse(weight, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
                    Console.WriteLine($"PASS protected cases at weight {weight}"); break;
                case ["budget"]: Budget.Run(); break;
                case ["export"] or ["verify"]:
                    string path = Path.Combine("docs", "cases.js");
                    var cases = new List<Report>();
                    foreach (var scenario in Investigation.Cases) cases.Add(await Investigation.Run(scenario));
                    string script = "const recordedCases = " + JsonSerializer.Serialize(cases, Json) + ";\n";
                    if (args[0] == "export") await File.WriteAllTextAsync(path,script);
                    else if ((await File.ReadAllTextAsync(path)).ReplaceLineEndings("\n") != script)
                        throw new InvalidOperationException("Browser results are stale. Rebuild and run export from the repository root.");
                    Console.WriteLine($"{args[0]} OK | {cases.Count} case reports | {path}");
                    break;
                default:
                    Console.Error.WriteLine("Use serve, run [shared|parallel|unknown|gap|nested], test, review, mcp, regression, gate 0.15, budget, benchmark, export or verify.");
                    return 2;
            }
            return Environment.ExitCode;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }

    static void Print(Report r)
    {
        Console.WriteLine($"\n{r.Scenario} | {r.Title} | {r.Start}–{r.Finish} | {r.Runtime} minutes");
        foreach (var a in r.Agents)
        {
            Console.WriteLine($"  {a.Name} ({a.Calls}/6)");
            foreach (var line in a.Trace) Console.WriteLine("    " + line);
            Console.WriteLine("    Stop → " + a.Stop);
        }
        Console.WriteLine($"Recorded {r.Raw} − repeated {r.Overlap} = {r.Covered} minutes of known coverage.");
        Console.WriteLine($"Writer impact {r.WriterImpact?.ToString() ?? "unknown"} | Explained {r.Explained} | Open {r.Unexplained}");
        Console.WriteLine(r.Verdict + " " + r.Next);
    }

    static WebApplication Server(int port)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args=[], ContentRootPath=AppContext.BaseDirectory });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => {
            k.AddServerHeader = false;
            k.Limits.MaxRequestBodySize = 0;
            k.Listen(IPAddress.Loopback, port);
        });
        var app = builder.Build();
        app.Use(async (c, next) => {
            var h = c.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h["Cache-Control"] = "no-store";
            h["Content-Security-Policy"] = "default-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'; style-src 'self' 'unsafe-inline'; form-action 'none'";
            var allowed = $"127.0.0.1:{c.Connection.LocalPort}";
            if (c.Request.Host.Value != allowed || c.Request.Headers["Sec-Fetch-Site"] == "cross-site" && c.Request.Path.StartsWithSegments("/api"))
            { c.Response.StatusCode=403; return; }
            if (c.Request.Method != "GET") { c.Response.StatusCode=405; return; }
            await next(c);
        });
        var root=Path.Combine(AppContext.BaseDirectory,"docs");
        foreach (var (route,file,type) in new[] {
            ("/","index.html","text/html; charset=utf-8"),("/lab.js","lab.js","text/javascript; charset=utf-8"),
            ("/cases.js","cases.js","text/javascript; charset=utf-8"),("/heist.jpg","heist.jpg","image/jpeg"),
            ("/lab.css","lab.css","text/css; charset=utf-8") })
            app.MapGet(route,()=>Results.File(Path.Combine(root,file),type));
        app.MapGet("/api/run/{scenario}", async (string scenario, CancellationToken ct) => {
            if (!Investigation.Cases.Contains(scenario)) return Results.NotFound();
            try { return Results.Json(await Investigation.Run(scenario,ct),Json); }
            catch (TimeoutException) { return Results.StatusCode(504); }
        });
        return app;
    }

    static async Task CheckHttp(bool load)
    {
        await using var app=Server(0);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient(new HttpClientHandler{UseProxy=false}) {BaseAddress=new Uri(address), Timeout=TimeSpan.FromSeconds(8)};
        foreach(var resource in new[] {"/","/lab.css","/lab.js","/cases.js","/heist.jpg"})
            if ((await client.GetByteArrayAsync(resource)).Length == 0) throw new Exception($"Empty file {resource}");
        using var wrong = new HttpRequestMessage(HttpMethod.Get,"/") { Headers = { Host="wrong.invalid" } };
        if ((int)(await client.SendAsync(wrong)).StatusCode != 403 ||
            (int)(await client.PostAsync("/api/run/shared",null)).StatusCode != 405 ||
            (int)(await client.GetAsync("/api/run/invalid")).StatusCode != 404 ||
            (int)(await client.GetAsync("/Engine.cs")).StatusCode != 404) throw new Exception("HTTP boundary failed");
        var expected = new Dictionary<string,string>();
        foreach(var k in Investigation.Cases) expected[k]=JsonSerializer.Serialize(await Investigation.Run(k),Json);
        async Task<double> Time(int index)
        {
            string k=Investigation.Cases[index%Investigation.Cases.Length];
            long start=Stopwatch.GetTimestamp();
            var response=await client.GetStringAsync("/api/run/"+k);
            double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (response!=expected[k]) throw new Exception($"Unexpected result for {k}");
            return ms;
        }
        foreach(int n in load ? new[]{1,5,10,20} : new[]{5})
        {
            for(int i=0;i<5;i++) await Time(i);
            double[] timings=new double[load?100:10];
            await Parallel.ForEachAsync(Enumerable.Range(0,timings.Length),new ParallelOptions{MaxDegreeOfParallelism=n},
                async(i,_)=>timings[i]=await Time(i));
            Array.Sort(timings);
            Console.WriteLine($"PASS | {timings.Length} loopback HTTP reports | up to {n} in flight | p95 {timings[(int)Math.Ceiling(.95*timings.Length)-1]:F3} ms");
        }
        await app.StopAsync();
    }
}
