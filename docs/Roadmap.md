# Roadmap
Completed through 5.2g.3b: state, simulation, decisions, events, Ironclad, handoff, correctness audits and targeted optimization. See Changelog for history. Both 3b variants validated by user (205 tests each).

- 6.0: search concept agreed.
- 6.1a: deterministic reference DFS, terminal evaluator, limits, tests and benchmarks (validated: 211/211).
- 6.1b: uniform random rollouts, separate search RNG, safety limits and benchmarks (validated: 216/216).
- 6.1c: deterministic UCT MCTS, robust child, reusable working state, compare with DFS (validated: 222/222).
- 6.1d: full combat policy evaluation, fixed world seed, four scenarios, five budgets (validated: 224/224).
- 6.1e: deterministic diagnostics, best path capture and replay, random ties and retained incumbent comparison (validated: 226/226).
- 6.2a: observation model, sampling unknown information and leakage tests (validated: 231/231; normal decisions only; pending decisions remain open).
- 6.2b.1: PIMC root aggregation (validated: 234/234; known strategy-fusion limitation).
- 6.2b.2: restricted pending selections and full policy comparison (validated: 237/237).
- 6.2c.1: observation-branching root-sampled MCTS (validated: 243/243).
- 6.2c.2: full policy comparison on fresh worlds, 6k/30k budgets and selected PIMC baselines (validated: 246/246; D measurements archived).
- 6.2c.3: opt-in ISMCTS cost, tree and observation fragmentation diagnostics; isolated allocation benchmarks (validated: 251/251; diagnostics and 14 BDN cases archived).
- 6.2c.4: exact compact observation key with reusable lookup scratch and collision-checked owned payloads, original string path as reference (validated: 262/262; paired measurements archived).
- 6.2c.5: reusable ISMCTS world sampling, same determinization and RNG, fresh-clone reference retained (validated: 276/276; paired measurements archived).
- 6.3a.1/6.3a.2: privileged exact-world identity and opt-in deterministic DFS/MCTS diagnostics (validated: 317/317; exact duplication measurements archived).
- 6.3a.3: optional deterministic DFS completed bounded-subtree table (validated: 340/340). Same exact state + remaining depth, no incomplete entries, preserve reference. Real savings workload-dependent, keep opt-in.
- 6.3a.4: deterministic MCTS exact state/depth graph, separate edge visits/value from shared state arrivals and outgoing policy (validated: 356/356). D 100ms policy promising but small sample and cost higher; opt-in graph retained. Further transposition/normalization evaluation deferred to larger realistic content.
- 6.3b.1: optional Uniform/Weighted/Mixed rollout strategies on ordinary deterministic MCTS, isolated EndTurn weight experiment (validated: 385/385). Weighted4 strongly improves D actual policy and modestly improves C HP; both alternatives retained, no default or information-search changes.
- 6.3b.2: configurable voluntary EndTurn weight (1/2/4/8/16) sensitivity, known vs fresh seeds, first-search winning signals, low budgets and optional extended policy (validated: 421/421; full and extended results archived). Weight16 preferred candidate; keep default Uniform.
- 6.3b.3: opt-in 1/4/8/16 restricted rollout weights, equal-iteration world-split sweep and cooperative overall-time comparison, actual restricted C/D policy (validated: 451/451, 1536 actual combat attempts, 43 missing recommendations explicitly identified; all fixed budgets complete). Preserve Uniform and coverage checks.

## Agreed post-search roadmap (2026-12-20)
The search milestone is closed. Work in validated increments, revisit sequencing with evidence and user preferences, not a waterfall. No change to search defaults.

- **7.1 — manual Combat Workbench** (validated 465/465 and Windows GUI smoke by user): fixed starter and A–D/DPending fixtures, seed, legal actions, pending choices, zones, modifiers, terminal and exact reset; WPF separate from tested headless session.
- **7.2a — scenario editor / initial recipe JSON** (validated 508/508 and manual GUI by user): editable deck/order, player/enemy stats, starting buffs and optional opening resource overrides; versioned initial recipe import/export; exact built-in parity. No live-state dump.
- **7.2b — lossless running-combat snapshot:** separately serialize logical world including identities/tombstones, typed slot cursors, RNG, piles, subscriptions, effects and pending decisions; exact continuation round trips and malformed snapshot rejection. No raw internal-layout persistence; validated 562/562 and manual snapshot/continuation/reset by user. Separate current and reset logical worlds; WPF open/save, no history/replay.
- **7.3a — interactive action analysis** (validated 615/615 and successful manual GUI by user): modeless search UI, six MCTS/PIMC/ISMCTS policies, independent search settings, explicit apply, coverage/stop diagnostics, opt-in partial Visits fallback for WorldMean, detached worker, cancellation, stale-result guard; fix Expect A Fight display name. No live readiness claim.
- **7.3b — assisted / automatic play** (candidate, 666 expected): incremental one-action/next-turn/full-combat loop with real committed decisions and fresh observation each step, whole-run wall/decision caps, cancellation and explicit stop reasons. Batch policy comparisons and privileged DFS/transposition controls deferred until useful.
- **7.4 — debug and usability:** undo/redo, replay/history, effect trace, manipulation and reproducible export; console input optional. Scope incrementally; defer lower-priority polish when content becomes more useful.
- **7.5 — foundational combat statistics (user priority, directly after client):** start with cards drawn/played, energy, damage/block and overkill/unused block as feasible, explicitly define attribution/denominators; descriptive only, no fitness change. Optional recording outside copied CombatState except fields that affect rules, with disabled-path regression/benchmark checks if Core instrumentation becomes necessary. Richer causal/deck-order analysis later.
- **8 — enemy infrastructure and Act 1 encounters:** enemy policy/intents and RNG/observation semantics, regular encounters, elites and bosses; add real-run fixtures incrementally and evaluate search quality/time again. Preserve synthetic controls. Actual run dataset available from user; inspect content/version, distinguish reconstructed scenarios from observed exact snapshots.
- **9 — combat relics and potions:** incrementally cover Act 1-reachable Ironclad combat effects, including complex reactions and persistent counters; coverage matrix and explicit unsupported-state warnings. Pure macro effects later; potion subset comparisons as possible early resource trade-off analysis, not a final utility function. Exact scope to be confirmed from versioned data.
- **Regent — interleave with enemy/relic/potion expansion:** previously deferred phase 5.3 superseded by this plan; user wants strategy insights, prioritize after enemy infrastructure when compatible content and reference data available. Further characters later.
- **10 — integration:** observation/game adapter, reproducible action traces, timing/cancellation safety, recommendation workflow. Target v0.1: practically usable Ironclad *fight* solver for supported Act 1 fights; autonomous route/reward/macro decisions separate.
- Later: more content/characters, richer statistics and deck sensitivity, parallel/anytime search, nested MCTS quality reference, policy/value learning, run-level simulator with independent RunState, full-run agent. No speculative code commitment; retain existing algorithm alternatives and benchmark history.
