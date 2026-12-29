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

If I get one fix, I fix the lock. At the shared gate that buys me sixteen minutes and a 06:08 finish. On independent paths the file is closed at 05:52 and the totals pass at 05:54. It leaves on time.

One more test. A separate trace shows 54 minutes of required work, plus 18 minutes behind the lock with no catch-up. I have both wait intervals and a 06:24 finish, but I've lost the writer handoff. Can I close the ticket because the numbers add up?

<details>
<summary>Read the DBA’s answer</summary>

The earliest possible release was 06:12. I can't promise either fix would have moved the actual release. I can show 30 minutes of wait coverage. I still owe you twelve minutes of explanation. The clock tells me when the writer stopped. I need the dependency trace to tell me who cared.

</details>

[Start again](README.md) · [Run live C#](../README.md#run-it-locally) · [Replay the SQL timeline](../sql/README.md) · [Try the review gate](../docs/GUARDS.md) · [SQL Server Insider](https://sqlinsider.com/)
