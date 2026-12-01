# Ideas for later

Things suggested during development that are not implemented yet.

## Hunter kills reduce the sunrise timer

- Every Hunter the Survivor eliminates (with a trap) greatly reduces the time left until sunrise, so fighting back is rewarded and a Survivor who is good with traps can end the round sooner.
- Not implemented. Where it would go: `GameManager.OnActorDied` in `Assets/Scripts/GameManager.cs` (the `else` branch that does `HuntersLeft--`), by increasing `Elapsed` (the round clock counts up to `RoundLength`).
- Open questions: how much time per kill (a flat amount, or a growing amount per kill)? What happens with a kill during a blackout? Should the HUD show a "-1:00" popup when it happens?
