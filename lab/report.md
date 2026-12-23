# What can I put in the ticket?

Saturday Export III · 4 of 4 · The handoff

The independent writer finished at 05:52. The query finished at 06:12. The customer got the file at 06:12, eighteen minutes late. Fixing the writer would save zero minutes of delivery time.

| Scenario | Writer impact | Unexplained | What to check next |
| --- | ---: | ---: | --- |
| Shared gate | 12 min | 0 | Repeat with the lock unchanged and the writer stall removed. |
| Independent paths | 0 | 0 | Check the upstream blocker at the time of the wait. |
| Dependency missing | Unknown | 12 min | Collect branch completion times and the handoff between tasks. |
| Writer end missing | Unknown | 12 min | Get the writer’s stop event for this execution. |
| Nested and shuffled waits | 12 min | 0 | Sort the intervals and carry forward the furthest end. |

One more test. I have both complete wait intervals and a 06:24 finish, but I’ve lost the dependency trace. Can I close the ticket because the numbers add up?

<details>
<summary>Read the DBA’s answer</summary>

I can account for the verified 18-minute lock delay. I can show 30 minutes of wait coverage. I still owe you twelve minutes of explanation. The clock tells me when the writer stopped. I need the dependency trace to tell me who cared.

</details>

[Start again](README.md) · [Run live C#](../README.md#run-it-locally) · [Replay the SQL timeline](../sql/README.md) · [Try the review gate](../docs/GUARDS.md) · [SQL Server Insider](https://sqlinsider.com/)
