# Offline balance simulation

Run from the repository root with PowerShell 7. The script looks for the Unity editor's bundled .NET 10 SDK on Windows. Use `-Dotnet` to supply a different SDK executable. No Unity process or external packages are required.

```powershell
pwsh -NoProfile -File Tools/Simulation/Run.ps1
pwsh -NoProfile -File Tools/Simulation/Run.ps1 -Start 42 -Seeds 1 -Workers 1 -Output Build/replay.csv
```

With the .NET 10 SDK on PATH the equivalent full run is

```sh
dotnet run --project Tools/Simulation -c Release -- 400 1 4 Build/simulation.csv
```

The default batch runs seeds 1 through 400 on all five maps, producing 2,000 rows sorted by seed and table size. The output path is overwritten. A single seed replays five games. Each map uses the corresponding 2–6 player preset in `Standard.cs`. Keep that fixture and `TestMaps.Settings` aligned with changes to the Unity catalogue. Seats act individually. The engine and each bot have separate random streams. Each bot sees only its own filtered snapshot.

## Reading the CSV

- `winner_position` starts at 1 for the first mover. The bot order rotates Easy, Normal and Hard with each seed, starting from the first mover. Compare victories per seat entered. These are mixed tables and opponents are correlated with position.
- `fair` reports the map generator's fairness check. The batch keeps outliers so the seed can be investigated.
- `turns` counts individual player turns, excluding setup. `commands` counts all accepted actions including setup. `wait_commands / wait_samples` estimates activity between ending a turn and starting the next turn for the same seat. It includes trade replies and discards. It does not measure elapsed time or network latency.
- `deals` counts completed player trades. `offers` includes counteroffers. Bank trades, raider movements and bank shortages are separate event counts.
- `status` is `won` after victory and final state validation. A refused command, exception, more than 1,000 turns or 10,000 actions without victory yields a failure row with winner position 0 and a nonzero process exit. Summary statistics for winners and duration exclude failures.
