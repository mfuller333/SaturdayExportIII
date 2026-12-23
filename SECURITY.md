# Running Saturday Export III safely

Use invented data on a computer you trust. Keep real traces, company names, production hostnames, connection strings, tokens and customer information out of this lab and its issues.

## Local access

[Program.cs](Program.cs) listens on `127.0.0.1:8766` for the local exercise. It allows GET requests to a fixed set of assets and five synthetic reports. It checks the host and rejects API requests marked cross-site by the browser. Those checks do not authenticate a user. Other processes on your computer may access the listener. Keep it on loopback, avoid shared hosts or port forwarding and press Ctrl+C when finished.

Offline playback reads the files beside `docs/index.html`. The portable C# demo uses no database credentials, cloud models or live SQL connections. The tests and benchmark start a temporary HTTP listener on a local port.

## Memory and approval

- The [MCP process](Memory.cs) serves three fixed synthetic lessons over standard input and output. It has no HTTP endpoint, file lookup or arbitrary SQL option. Use only trusted clients.
- The [review command](Review.cs) checks the sample identity, transaction, log usage and age. Typing `APPROVE` can display a diagnostic query. The program cannot execute it or terminate a session.
- Each final review decision appends synthetic fields and timestamps to `SaturdayExportIII/review.jsonl` under the current account’s local application data folder. The program prints the path. The log is plain text and disposable. Anyone who can write it could change it. Keep it out of source control. See [review details](docs/GUARDS.md).
- Agent deadlines and tool limits bound the lab’s investigation. They do not replace database permissions, isolation or operator review.

## Optional SQL

Read [the SQL guide](sql/README.md) before using a disposable SQL Server 2025 database. The standalone timeline uses table variables. The separate embedding extension creates tables and an index and can transmit synthetic text to a configured model. Review the target, permissions and cost before opting in. Never place model keys in scripts or screenshots.

## Report a security issue

If the repository provides private vulnerability reporting, use that channel. Otherwise contact the maintainer privately. Include the commit or package, platform, affected step and a minimal synthetic example. Leave sensitive details out of public issues, screenshots and logs.

## Maintainer checks

Review changes to workflows, lock files and pinned action revisions. Confirm that CI keeps read-only repository permissions and that Windows packages contain only the intended output. Recheck the HTTP, MCP and human review boundaries after changes.
\n## SQL Server 2025 investigations\n\nUse the [dedicated lab](sql/agents/README.md) only on an isolated test instance. It persists synthetic evidence and review history. Fixed synthetic descriptions go to the local Ollama embedding service. Keep database access private and separate from production. The GitHub workflow accepts the Developer license for a disposable instance, generates temporary credentials and publishes no database or model artifacts.\n
