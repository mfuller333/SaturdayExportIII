# Same waits. Different finish line.

Saturday Export III · 3 of 4 · Independent paths

In the shared case the file finishes at 06:24. Removing the writer stall brings it back to 06:12. Twelve minutes recovered.

Now I’ve changed one thing. The two tasks start at 05:00 and work independently on available data. Delivery waits for both to finish. All wait timestamps stay the same.

| Path | Useful work | Extra wait |
| --- | ---: | ---: |
| Query | 54 min | 18 min |
| Writer | 38 min | 14 min |

What time does the file go out?

- [A · 05:52. The writer has finished.](early.md)
- [B · 06:12. The query finishes last.](report.md)
- [C · 06:24. Same waits, same thirty minutes.](early.md)

[Revisit the shared gate](clock.md) · [Restart](README.md)
