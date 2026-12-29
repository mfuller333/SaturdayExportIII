# Six agents and a clock that only runs once

The writer stalled for 14 minutes. How many reached the customer? Give the agents the same waits on two different paths and compare the results.

### Use a GitHub VM for one investigation

Run the [SQL Server 2025 lab workflow](../../.github/workflows/sql-lab.yml) in a copy you control. On the default branch, open **Actions → SQL Server 2025 lab → Run workflow**. GitHub requires write access and Actions enabled. Review the workflow before running it. It accepts [Microsoft’s container license](https://aka.ms/useterms) for a disposable Developer instance and downloads the [Qwen3 embedding model](https://ollama.com/library/qwen3-embedding:0.6b) into local Ollama on the runner.

Open the job log to see the assertions. The job has a 15-minute timeout and uses no production credentials or paid inference API. [GitHub runner usage](https://docs.github.com/en/billing/concepts/product-billing/github-actions) may count against your allowance. The VM and its database disappear after the job. To keep the evidence, use the local option below.

### Keep the evidence on your own computer

Use a dedicated [SQL Server 2025 Developer Edition](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) instance for free development and testing, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Ollama](https://ollama.com/download). Start Ollama locally. The lab sends embedding requests to 127.0.0.1 on port 11434. Use synthetic questions only. You do not need a chat model or a GPU.

Use a new, empty lab database. In SSMS, run the following once on your isolated SQL Server 2025 instance. If the name is already in use, stop and choose a different isolated instance.

~~~sql
CREATE DATABASE SaturdayExportIII;
~~~

Run PowerShell in the repository root. This example uses Windows integrated authentication to the default instance on your computer. Change localhost for a named instance. TrustServerCertificate is for this isolated local exercise only. Use a trusted certificate outside the lab. Never commit a connection string.

~~~powershell
ollama pull qwen3-embedding:0.6b
$env:III_SQL = 'Server=localhost;Database=SaturdayExportIII;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
dotnet build sql/agents/Agents.csproj -c Release
$lab = 'sql/agents/bin/Release/net10.0/Agents.dll'
dotnet $lab init
dotnet $lab run shared
~~~

Use the evidence ID from the shared run when proposing the lesson. Use the returned lesson ID for approval and retirement. The numbers below assume a fresh database. Review the proposed advice before approving it.

~~~powershell
dotnet $lab propose 1 "Check the dependency before assigning the writer delay."
dotnet $lab lessons
dotnet $lab investigate 1
dotnet $lab approve 1
dotnet $lab investigate 1
dotnet $lab run parallel
dotnet $lab run unknown
dotnet $lab run gap
dotnet $lab run nested
dotnet $lab history
dotnet $lab retire 1
dotnet $lab show 3
~~~

In the shared replay the query feeds the writer. Either wait stops the same stage. On independent paths a batch is already in staging at 05:00. The writer closes the file at 05:52. A separate SQL query checks that batch against the load totals and clears release at 06:12. These times are synthetic. The demo does not write a customer file or actually run that totals query.

The shared writer contributes 12 minutes. The independent writer contributes zero. Unknown dependencies and incomplete observations leave time unexplained. An older report keeps the original reasoning after you retire a lesson.

The shared lesson qualifies when you investigate the same evidence again. On the independent run its six-field evidence similarity is 0.80, below 0.95. No shared lesson is recalled. The nested shared case passes the evidence check. In the two incomplete cases the lab still knows the lock stopped required work. Neither case can establish the writer's contribution.

### Why two vectors?

Ollama embeds a fixed synthetic description of the incident for each case and its lesson. The model never receives free-form review notes. SQL Server stores the 1,024-dimensional embeddings and ranks approved cases using cosine similarity. A second six-number vector checks whether the intervals and dependencies fit. It requires a similarity of at least 0.95. The elapsed-time calculation still comes from the timeline. The separate [vector-index exercise](../README.md) is optional. The full lab needs no preview switch.

### Run the checks

Use `dotnet $lab test` only on a fresh, initialized, empty database instead of running the walkthrough first. The test writes synthetic reports and automated review decisions. GitHub starts with a new database every time, then opens separate C# processes to verify history and read a stored report. You can also inspect [the schema](Setup.sql) and [the investigator](Program.cs).

The full path requires SQL Server 2025. A new investigation requires the local model. There is no SQLite or cloud fallback. Init needs schema creation privileges. The hosted test runs the investigations using a dedicated login with SELECT, INSERT and UPDATE only on the iii schema. The demo review process is single-user. Separate reviewer permissions before considering any real deployment. Keep your lab isolated.
