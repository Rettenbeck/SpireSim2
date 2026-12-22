# Foundational combat statistics (7.5)
Descriptive measurements of **actual simulated combat**, not game-fidelity verification, search fitness or a causal card rating. The same metrics apply whether the user, a search recommendation or automatic player commits the real decision. Search simulations use a separate simulator without a metric sink.

## Definitions
| Metric | Measurement |
|---|---|
| Drawn | Successful normal draw (fast or listener-aware path) and Innate opening draw, by card identity at the event. Not hand creation/return/tutor. No failed draw on full hand or NoDraw. |
| Chosen | Non-autoplay QueueCardPlay, including a manual, recommended or solver-chosen card even if zero energy. |
| Autoplay | Engine free QueueCardPlay, not the Workbench auto-play button; not reserved cards never actually played. |
| Executions | QueueCardExecution starts, including each replay. A fatal interruption may cancel later effects of a started execution. Executions/draw is an observed ratio, not a probability (can exceed 1); no draws = unavailable. |
| Energy paid | Actual energy removed for chosen card (including X or reduced/free cost); no stars in this version. |
| Energy available | Checkpoint starting energy + opening setup adjustment + granted energy (base 3 per resolved turn start plus gains). Expired = replaced at new player turn; other removed = negative GainEnergy, remaining = current energy including terminal. Used fraction = paid / available when positive. |
| Outgoing damage | Calculated player-to-enemy damage after modifiers, before block; sum = enemy block consumed + actual enemy HP lost + overkill. On fatal hit captured before deletion; no damage for unexecuted effects. |
| Block | Actual player block gained after modifiers, absorbed from damage, expired at reset after Barricade calculation, current remaining. Available = checkpoint starting block + setup adjustment + gained. Used fraction = absorbed / available when positive. Terminal remainder is shown separately, not called expired. Absorbed is block consumed, not a counterfactual measure of HP saved. |
| HP | Incoming calculated damage (including retaliation); actual HP lost to damage, other HP lost (LoseHp), actual HP gained (heal and modeled Feed gain). No counterfactual prevention/utility. |
| Reshuffles | Actual discard-to-draw reshuffles in ordinary draws and Cascade reservations; excludes opening shuffle. A reshuffle count is not exactly a deck cycle if cards are retained/exhausted/generated. |

Total enemy HP damage / paid energy and block gain / paid energy are aggregate descriptive ratios only, unavailable for no paid energy. Direct card damage/block are attributed to the actual card ID when present. E.g. Juggernaut/Feel No Pain/Thorns effects without a card ID are in explicit unattributed totals. No per-card split of pooled block consumption/expiry, no causal Power value; future causal/deck-order analysis separate. The card table groups by definition and upgrade, or by entity + definition + upgrade (upgrades/transformations can split one physical instance). Include current live card identities with zero observed contribution. Historical observed variants remain. Rows are detached. Energy/block balance difference = available minus used/expired/removed/remaining; 0 indicates reconciliation, not proof every event is covered.

## Ownership and coverage
Optional ICombatMetricSink is a value-only observation on a dedicated CombatSimulator, null by default, outside copied CombatState. No extra events, subscriber effects or RNG. Sink must not throw, reenter, mutate combat objects or consume RNG. Existing new CombatSimulator(data) behavior remains except null checks. Workbench creates isolated real simulator with capture sink; PreparedCombatSearch uses fresh null-sink simulators. Metrics captured at actual operation points; no reconstruction from post-decision deltas (which lose overkill, transient draw/play and block details).
Fresh scenario records opening including innate, powers, and scripted DPending opening selection setup; DPending prior played card counts but recorded decision count starts at zero at the session's first boundary. Debug overrides separated as signed opening adjustments. Each successful action stages sparse counters beside the privately owned history boundary; failure discards them. Undo/redo/jump aggregate only applied prefix; commit branch discards redo deltas. When 256 retained history cap prunes entries their metrics fold into prefix aggregate, so live totals keep full observed coverage; Reset returns initial recorded opening. No observation on speculative simulation, invalid actions or view refresh.
Existing snapshot/replay schemas unchanged. Opening .combat.json starts a **partial** baseline with current energy/block and no prior event counts. Opening .replay.json starts partial coverage at oldest retained origin, replays recorded actions including redo suffix but sums only saved cursor; does not know opening/pruned events before origin. Original Reset checkpoint from file is also partial. No invented previous draws. To collect complete fresh combat metrics start scenario rather than load checkpoint. Runtime metrics currently not serialized/exported; no batch report or macro persistence yet.

## Validation
32 new tests (753 expected). Exact key and RNG parity with instrumentation on/off, direct numeric ledgers, terminal/branch/search isolation. Author SDK unavailable. Core hot code changed via optional checks, so performance requires paired measurements. Run in 7.4 and 7.5 on same plugged-in idle laptop:
```
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*SimulationBenchmarks*" "*GeneralEffectBenchmarks*" "*ReplayBenchmarks*" "*RolloutBenchmarks*" "*MctsBenchmarks*"
```
In 7.5 only also run:
```
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*CombatMetricBenchmarks*"
```
New four cases compare disabled vs enabled lightweight counting sink on Strike and EndTurn, same CopyFrom setup. Counting sink not the actual Workbench aggregate/UI cost; disabled path and real search performance compared against 7.4. Keep raw BenchmarkDotNet reports and setup console values; do not conclude no regression before measurement. 
