# Same waits. Different finish line.

Saturday Export III · 3 of 4 · Independent paths

In the shared case the file finishes at 06:24. Removing the writer stall brings it back to 06:12. Twelve minutes recovered.

This time the load staged the whole batch before 05:00. The writer reads those rows. A separate SQL query compares that batch with the load totals. Both start at 05:00 and keep the same waits. I can release the file only after the writer closes it and the totals match.

| Path | Useful work | Extra wait |
| --- | ---: | ---: |
| Totals check | 54 min | 18 min |
| Writer | 38 min | 14 min |

What time does the file go out?

- [A · 05:52. The writer has finished.](early.md)
- [B · 06:12. The query finishes last.](report.md)
- [C · 06:24. Same waits, same thirty minutes.](early.md)

[Revisit the shared gate](clock.md) · [Restart](README.md)
