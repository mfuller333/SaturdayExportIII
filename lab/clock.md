# At 05:28, who’s still waiting?

Saturday Export III · 2 of 4 · The shared gate

| From | Until | Stalled work | Count once |
| --- | --- | --- | ---: |
| 05:10 | 05:26 | Query | 16 |
| 05:26 | 05:28 | Query and writer | 2 |
| 05:28 | 05:40 | Writer | 12 |

At exactly 05:28 the query is free. The writer still has twelve minutes to go. Our intervals include the start and exclude the end. The union covers 30 minutes.

In this replay the query feeds the writer. The writer can still have an earlier batch buffered when the query blocks. The handoff trace gives me a second piece of evidence. Every minute of useful progress on this stage requires both tasks to be available. Either stall stops the same clock. The baseline has 54 minutes of work and none of these extra stalls.

If I fixed the writer alone and the lock stayed exactly where it was, how much earlier would I get the file?

- [A · 14 minutes. Remove every minute on the writer’s trace.](double.md)
- [B · 12 minutes. The lock still covers the first two.](join.md)
- [C · Zero. Overlap means the whole writer stall is free.](double.md)

[Reopen the case](README.md)
