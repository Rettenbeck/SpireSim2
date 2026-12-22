# Automatic combat play (7.3b)

Automatic play is opt-in in the existing modeless analysis window. The same six policies and information boundaries as in [InteractiveSearch](InteractiveSearch.md) apply. Manual Analyze actions never commits a decision.

| Mode | Stop condition |
|---|---|
| One action (default) | One real decision committed, even if it is only a pending selection |
| Next turn | Actual combat turn differs from the original turn |
| Combat end | Victory or defeat |

Every mode also stops for terminal state, real action limit, total wall-time limit, cancellation, external session change, unsupported/no legal decision, missing recommendation or failure. A terminal result takes precedence over reaching a mode/decision target at the same commit, unless cancellation or stale state is observed first. No rollback of earlier committed actions. Continue manually, start a new run, Reset or load a checkpoint.

## Budget and progress
- All ordinary search settings apply **per real decision**. Defaults unchanged: ISMCTS Visits, 6000 total iterations, 1000ms search cap, rollout weight16. No automatic increase of budget or policy switching. PIMC WorldMean may abstain; the existing explicit Visits fallback retains the coverage guard.
- Real decision cap 200 by default, 1–10000. Counts actual successful PlayCard, EndTurn, SelectCard or FinishSelection commits, not simulated actions or turns. Even forced actions are searched; no shortcut.
- Total wall-time cap 60000ms by default; 0 disables, maximum 3600000ms. Monotonic clock includes preparation, worker, presentation between decisions and step delay. Per-search time bound is clamped to remaining whole milliseconds (and max120000ms), including when per-search setting is 0. Check deadline before capture, after capture and immediately before each commit. A cooperative worker or atomic real action can overshoot; never start another after expiry is observed. No hard realtime guarantee.
- Delay 150ms by default, UI-only, 0–5000ms, clamped to remaining budget. Settings locked during running worker. Use Stop / Cancel or change the real combat. Closing cancels; no live state is accessed from the worker.
- Search seed = unchecked base independent seed + committed action count, modulo 2^64. First search equals manual fixed-budget search with same settings. No dependence on actual combat seed/order/PCG. Fresh observations every decision, including new pending choices.
- Counters: committed real actions, prepared searches started, completed samples and simulated actions from accepted-provenance reports observed before stop, applied Visits fallbacks and elapsed. A cancelled/stale/late discarded worker's diagnostics need not be included; totals are not full profiling telemetry. The root table shows the last executed analysis (historical) or a valid no-recommendation result; Apply disabled for auto results. Main history contains actual actions only; 7.4 retains the exact bounded timeline including source and search settings.

## Ownership contract
CombatAutoRun is a platform-neutral state machine (not a background session owner). Create/PrepareNext/Accept/FailSearch/Cancel/ObserveSession are called on the session-owning thread. PreparedCombatSearch.Run alone may run on another thread. At most one prepared request is pending. A result must be from that request, same session identity and revision and have a noncancelled recommendation among visited legal actions. The normal transactional application path performs the final legality check; no search world is ever installed in the live session. Each successful commit advances ExpectedRevision, allowing the UI to distinguish its own refresh from external mutation. Manual mutation, loading/resetting or even restoring an identical snapshot increments the session revision and invalidates pending results. Failed/no-op UI interactions that do not mutate the session need not stop it. On explicit stop, outstanding worker results cannot commit. Callers must also cancel worker token to avoid wasting computation.

No Core/Search algorithm behavior, fitness, rules, snapshot fields, batch policy comparison, effect stepping or historical tree reuse changes. 7.4 adds separate replay files; history navigation is an external session change and cancels in-flight automation. Privileged exact MCTS remains explicitly labeled diagnostic only. This is a lab client for existing synthetic combat content, not live integration or a solver strength certification. See Workbench.md for smoke tests.
