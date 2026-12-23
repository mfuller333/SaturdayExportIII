# From a clue to a reproducible test

Start with a [bug](.github/ISSUE_TEMPLATE/bug.yml), [agent proposal](.github/ISSUE_TEMPLATE/agent.yml), [lesson](.github/ISSUE_TEMPLATE/lesson.yml) or [enhancement](.github/ISSUE_TEMPLATE/enhancement.yml). For security concerns use [private reporting](SECURITY.md). Keep all examples synthetic.

1. Give the run window, baseline, half-open waits and completion dependency. State what was observed, the expected verdict and what remains unknown. Include a control where the outcome should differ.
2. Create a branch from `main`. Add a failing check to [EngineTests.cs](EngineTests.cs) or the relevant test suite. For a ranking change, replay [Case 10](Regression.cs) and every previously protected result.
3. Follow [the clean build](README.md#run-it-locally) and run `test` and `verify`. The local HTTP checks require a free loopback port. Report the OS, SDK version and any skipped exercises.
4. When a deliberate engine change affects the recorded browser cases, run the commands below. Review the exact differences in [cases.js](docs/cases.js). Keep the guided [text case](lab/README.md), article and expected numbers in sync.
5. Compare offline playback and live C# output. Exercise prediction, replay and reset by keyboard. Check a narrow screen and the missing-evidence case. Include synthetic before and after results in the [pull request](.github/pull_request_template.md) for human review.

## Refresh the offline replay

Run from the repository root after a Release build. The first command overwrites `docs/cases.js`. Rebuilding copies the recorded result to the server output folder.

```console
dotnet run -c Release --no-build -- export
dotnet build -c Release --no-restore -warnaserror
dotnet run -c Release --no-build -- verify
dotnet run -c Release --no-build -- test
```

To add a case, update the scenario list, capture, engine tests, browser choices, replay and walkthrough together. Do not hand-edit the recorded verdict. Avoid generated binaries, local review histories, credentials and real incidents.

See [agent guidance](AGENTS.md), [release checks](.github/workflows/checks.yml) and the [optional SQL setup](sql/README.md).
