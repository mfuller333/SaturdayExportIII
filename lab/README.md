# The time heist

Saturday Export III · 1 of 4 · [SQL Server Insider](https://sqlinsider.com/) · [Read Part II](https://sqlinsider.com/2026/12/22/beyond-bedrock-building-an-ai-assistant-that-learns/)

![The detective and the robot chase a raccoon carrying a slice of the clock](../docs/heist.jpg)

The export started on time at 05:00. It usually takes 54 minutes. At 06:24 I have the file, a green check mark and someone on the phone who’d like to know what happened to the other half hour.

| Task | Wait | Minutes |
| --- | --- | ---: |
| Export waiting on 142 | 05:10–05:28 | 18 |
| Session 142 waiting on 208 | 05:10–05:28 | 18 |
| File writer stalled on output | 05:26–05:40 | 14 |

The query and writer belong to this run. The query is required for release. We don't yet know where the writer got its rows. How many distinct minutes does the clock show with at least one of these waits active?

- [A · 50. I have a calculator and I’m prepared to use it.](receipts.md)
- [B · 32. Count the blocking chain once and add the writer.](receipts.md)
- [C · 30. Put all three rows on one clock.](clock.md)

This is a guided replay of synthetic data. Follow the links to make your choices. No answers are saved. [Run the C# demo](../README.md#run-it-locally) to see the six agents’ traces.

Want the assistant to remember last Saturday? [Open the full SQL Server 2025 lab](../sql/agents/README.md) for local embeddings, lesson review and saved investigations.
