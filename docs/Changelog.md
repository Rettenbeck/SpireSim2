# Changelog
| Phase | Main change | User-reported passing tests |
|---|---|---:|
| 1 | Typed state, clone/copy | 5 |
| 2 | Basic simulation | 13 |
| 3 | Pending decisions | 20 |
| 4 | Events | 27 |
| 5.1 | General effects | 35 |
| 5.2a | Basic Ironclad | 77 |
| 5.2b | Dynamic effects | 94 |
| 5.2c | Manipulation/exhaust | 104 |
| 5.2d.1 | Buff stacking/powers | 116 |
| 5.2d.2 | Complex powers | 129 |
| 5.2e.1 | AutoPlay/draw reactions | 137 |
| 5.2f.1 | Replay/Cascade | 148 |
| 5.2f.2 | Final twelve cards, Fatal, unplayable | 164 |
| 5.2g.0 | Documentation only, source unchanged | inherited 164, not rerun |

Original chronological README and mechanics preserved in history/.

| 5.2g.1 | Rule corrections and character pools; regression additions | 174/174 (fix1) |
| 5.2g.2a | Test-only state validator and 13 new cases | 187/187 (user validated) |

5.2g.1 validation fix: user reported 172/174 passing on Windows; CrueltyDamage expected 189 instead of 190 (floor(6 * 1.75) = 10), and HowlReturnsToDiscard ignored the initial exhaust counted by CreateCard/MoveCard after StartCombat. Corrected both tests; Howl checks unchanged combat exhaust count across both turns. No production code changes. Corrected candidate subsequently validated by user; 20 benchmark cases recorded.

| 5.2g.2b | Sequential exhaust continuation ordering fix; five audit cases | User validated 192/192; 20 benchmarks |

| 5.2g.2c | Fatal Thorns before outcome; attack flag; dynamic overrides; execution marker copy; 11 audit cases | User validated 203/203; 20 benchmarks |

| 5.2g.3a | Benchmark-only analysis suite and revised proposed roadmap | 203/203; all 62 benchmark cases reported |

| 5.2g.3b | Ordered enemy index; single-pass override and cold fatal helper | 205 expected; pending |

## 6.1a
User validated both 3b variants (205 tests each). Archive 62 full and 20 index-only cases. Add reference DFS, HP evaluator, console demo, six tests and two benchmarks. Core unchanged. Candidate not executed by author. Consolidate current handoff and roadmap; record future extensions.

6.1a user validated 211/211; archive two benchmarks and setup statistics.

## 6.1b
Reusable uniform random rollout workspace, separate action RNG, explicit incomplete results, five tests and two benchmark cases. Core/GameData/DFS unchanged. Candidate not executed by author.

6.1b validated by user: 216/216; archive both rollout measurements and setup statistics.

## 6.1c
Deterministic UCT, compact indexed nodes, root replay, robust child, explicit incomplete stop, root statistics, six tests, four benchmarks and exact branch quality console experiment. Existing engine and search sources unchanged. Candidate not executed by author.

6.1c validated by user: 222/222; archived measurements.
## 6.1d
Evaluation-only harness, per-combat invariant CSV, four scenarios and five budgets. Two tests; not executed by author. Existing algorithms unchanged.

## 6.1e candidate
6.1d user validation 224/224; raw original and extended CSV archived. C converges to 30 HP despite observed 41 HP at lower budget; D improves with budget. 100k original extension hit action limits. Add opt-in best-path diagnostics and random ties, retained incumbent experiment, two tests. No SDK validation by author.

6.1e: user validated 226/226; raw diagnostic data archived in history/6.1e.
6.2a candidate: restricted observation snapshot and independent draw/RNG sampling, five tests (231 expected). No changes to Core or existing search algorithms.


## 6.2b
6.2a validated by user: 231/231. 6.2b candidate: independent PIMC root visit sums and equal-world means, three tests (234 expected).


## 6.2b.2
6.2b.2: restricted pending observation support and full PIMC evaluation with paired world/search seeds, random and privileged references; no core changes. 6.2b.1 validated 234/234.

6.2b.2 validated by user: 237/237. Original and extended PIMC CSVs archived in history/6.2b. 6.2c.1 candidate: observation-branching root-sampled MCTS, exact restricted visible keys, six new tests (243 expected), no existing C# changes.

6.2c.1 validated by user: 243/243. 6.2c.2 adds ISMCTS full policy modes and fresh-seed comparison experiment; three new test cases (246 expected). No changes to search algorithms or simulation. SDK unavailable; execution pending.


6.2c.2 user validated 246/246 and supplied 224 D comparisons; raw CSV and summary archived in history/6.2c.2. ISMCTS improves with 30k iterations, but PIMC WorldMean 15x400 remains provisional practical baseline; no quality claim beyond these synthetic worlds.

## 6.2c.3 candidate
Add optional ISMCTS timing, tree-structure and sibling projection diagnostics; controlled opening and pending search-only experiment, three CSVs; isolated observation/sample/key and paired ISMCTS/PIMC BDN cases. Diagnostic projection does not normalize actual search keys or change UCT, RNG, budget accounting or legal actions. Five tests (251 expected), 14 new benchmarks (84 total). Core/GameData/other algorithms unchanged; SDK unavailable, validation pending. Larger scenarios deferred at user's request.


6.2c.3 validated by user: 251/251; raw 12-configuration diagnostics, 14 BDN cases and setup stats archived. Key creation ~60% of instrumented 30k runtime, allocations high (opening 30k 711.19 MB vs WorldMean 6.31 MB), actual simulated actions differ by less than .7%. Diagnostic projections indicate up to ~49.4% extra sibling outcomes in aggregate 30k, not proven safe merges.

## 6.2c.4 candidate
Representation-only compact visible integer keys with reusable lookup buffer, lossless masks for sparse attributes, hash + full used-span equality; freeze independently owned key on miss only. Same ISMCTS traversal specialized by key type, reference string path retained for same-build comparison. Seven new facts plus four theory cases (11 total, 262 expected), eight added BDN cases (92 total). Paired console experiment checks exact deterministic results and depth/root-edge statistics. Core, GameData, string serializer, observation and gameplay rules unchanged. SDK unavailable; execution pending.


6.2c.4 validated by user: 262/262; 22 BDN and 12 paired configs archived in history/6.2c.4, 17 common result/work fields match 6.2c.3. Compact probe zero measured allocation and ~11x faster, full search ~2x faster and allocations 76–78% lower. Key share now ~7.3% of instrumented 30k search.

## 6.2c.5 candidate
Reusable world sampling for ISMCTS only. Shared exact permutation/RNG code for owned Sample and borrowed SampleInto, per-search state and draw scratch; FreshClone reference retained, PIMC stays fresh. Paired console/BDN comparison with compact key held fixed. 14 new test cases (276 expected), six new BDN cases (98 total). No Core/GameData changes and no semantic normalization. SDK absent; execution pending.

## 6.2c.5 validation
User verified 276/276 and 28 BDN cases, 12 paired results; archive history/6.2c.5. Exact match of 21 shared columns to 6.2c.4. Full reuse 15.1–20.6% time and 59.5–62.7% allocation reduction vs fresh.

## 6.3a.1 / 6.3a.2 candidate
User explicitly chose prerequisites and measurement before 6.3a.3. Privileged exact logical-world key with minimal internal read-only Core inspection, complete collision checks and no normalization. DFS/MCTS opt-in redundancy diagnostics, no pruning or merges, cap and depth accounting, positive control and D fixtures. 41 new cases (317 expected), four BDN cases (102 total). SDK unavailable, execution pending.

## 6.3a.1/6.3a.2 validation
User verified 317/317, four BDN cases, 25 diagnostics + 193 depth rows. TargetSwap depth8 85.4% duplicate, D MCTS 30k 29.2%; exact key warmed probe 0 B. Raw archive history/6.3a.2. User approved deterministic DFS table.

## 6.3a.3 candidate
Optional per-call exact bounded DFS completed-subtree table (remaining depth in key, frame-local reservation, cap, discard global interruption). Preserve plain reference and diagnostic traversal; no leaf keying, score/path caching or core/MCTS/ISMCTS changes. Paired replay/equality experiment, 23 new tests (340 expected), eight BDN cases (110 total). No SDK, execution pending.

## 6.3a.3 validation
User verified 340/340; all 15 paired statuses/fitness/paths agree. Eight BDN cases and CSV archived in history/6.3a.3. D depth6 simulated actions -23.02%; DOpening6 ~2.37% faster with 317x allocation, TargetSwap8 3.44x faster, two shallow cases slower. Keep DFS opt-in; user approved 6.3a.4.

## 6.3a.4 candidate
Optional fixed-world MCTS layered exact-state graph, separate local incoming edge visits/reward and shared outgoing state policy. Lookup only first traversal per edge, depth key, cap fallback, actual-path backup, no caching of CombatStates or terminal results, zero cap control. Baseline MCTS, DFS, information algorithms and Core/GameData unchanged. 16 new tests (356 expected), 12 BDN cases (122 total), exact small oracle, full fixed-time/iteration search and D policy comparisons. SDK unavailable; execution pending.

## 6.3a.4 validation
User verified 356/356 and 256 oracle, 120 single-search, 64 policy rows, 12 BDN cases. All 128 oracle regrets agree. D 30k graph 9.29% hits of first-edge lookups, similar work, BDN 11–14% slower in D and ~7.4x allocation at 30k. 100ms D actual policy 5/8 vs 7/8 wins, small sample. Raw archive history/6.3a.4. Keep both transposition algorithms optional, revisit with larger realistic content and measurements per user.

## 6.3b.1 candidate
Isolated opt-in deterministic tree rollout action bias: Uniform reference, Weighted 4:1 over voluntary EndTurn, Mixed per-decision 50/50; forced/pending retain exact Uniform RNG. Lightweight integer sampler, no new state/heuristics, preserve simulator, evaluator, UCT and other search algorithms. 29 new tests (385 expected), 21 BDN cases (143 total); standalone, exact-oracle, single-search, 384 actual C/D combat measurements. SDK unavailable; execution pending.

## 6.3b.1 validation
User verified 385/385 and all six result files plus setup output, archived history/6.3b.1. Weighted4 D direct wins 73 vs6, 30k MCTS winning samples 742 vs72, full D policy 62/64 vs28/64 wins (600 14/16 vs0, 25ms 16/16 vs2). BDN +10–18% time, mainly more simulated actions; no material allocation increase, direct warmed 0 B. Historical Uniform 128/24/16 pairs identical on deterministic fields. User approved weight sensitivity.

## 6.3b.2 candidate
Configurable positive integer voluntary EndTurn bias; w=1 exact Uniform, w=4 exact Weighted, legacy Mixed preserved. Study 1/2/4/8/16 on old and new world seeds, 100/600/6000 and timed single search, 100/600/25ms actual C/D policy plus optional separate 6k/100ms extension. Root/first-search winning-sample diagnostics for sparse reward hypothesis. No changes to Core/GameData, UCT/evaluation or information/graph search. 36 new cases (421 expected), 25 BDN (168 overall), SDK unavailable; execution pending.


## 6.3b.2 validation
User confirmed 421/421, all seven reports including extended and 25 setup/BDN cases. Raw archive history/6.3b.2. 409600 direct rollouts, 1600 actual privileged policy fights, D600 Uniform0/32, w4 28/32, w16 32/32 with first-search signals all and no-win searches0/1136. High-budget weighted near plateau; w16 vs4 BDN +2.2–5.2% time, no material allocation increase. Exact overlap deterministic for weight1/4; keep default and transfer to restricted algorithms. User proposes future nested MCTS reference and requested search milestone retrospective/future-content planning after 6.3b.3.

## 6.3b.3 candidate
Opt-in restrictive rollout weight in PIMC/ISMCTS, unchanged default Uniform, existing world/tree APIs & RNG semantics. PIMC optional overall cooperative time deadline with remaining-world slices preserving strict coverage; no fallback. Add sample/accounting counters and restricted policy runner limits. Paired C/D actual policy 1152 fights plus optional100ms384, 1088 opening/pending single searches, weights1/4/8/16. 30 new tests (451 expected), 32 BDN cases (200 total); SDK unavailable, validation pending. No new game rules, default changes or graph changes.

## 6.3b.3 validation (2026-12-20)
User confirmed451/451 tests and all four results incl extended,32 BDN and setup cases. 24 historical Uniform pairs exact. Strong weighted results for both algorithms at600 iterations; weighted variants all win D at6000. PIMC15 timed strict coverage failures43/256 actual attempts, no fabricated defeat or fallback. ISMCTS still materially higher cost/alloc at equal iterations. Raw data and analysis in history/6.3b.3. Documentation-only validated checkpoint; no code or defaults changed, next milestone retrospective/roadmap discussion.


## 7.1 — candidate
Agreed post-search roadmap and user-added foundational statistics directly after client. New isolated net8.0 Workbench session and net8.0-windows WPF client, six fixed scenario recipes, deterministic load/reset, exact legal action/target application, pending choice handling, card piles/attributes, debug draw order, recent action display and terminal status. 14 new headless cases (465 expected), complete Windows build/test/manual validation pending; no author SDK. No changes to Core/GameData/Search/Console/Benchmarks or game rules. New roadmap, Workbench guide and updated current handoff; old validated handoff archived. No new defaults, serialization, search or statistics yet.


7.1 validated by user: 465/465 tests, client functioned without problems, intuitive and complete for scope, including DPending / Burning Pact.

## 7.2a — candidate
Split 7.2 into editable initial scenario recipes plus exact running snapshots. Headless validated construction/strict versioned JSON, detached recipe ownership, editor for 85 Ironclad definitions plus two lab entries, upgrades, ordered/shuffled decks, initial stats, dummy enemy list and starting player buffs, one-time opening overrides; WPF modal draft, save/open initial scenario files, scenario/reset parity. Example synthetic JSON. No Core/GameData/Search/Console/Benchmarks changes, no game rule changes. 43 new tests (508 expected); build/tests/GUI pending user. 7.2b separately handles true running snapshots.

## 7.2b — exact running-combat snapshots (candidate)
7.2a user manually tested many cards and combinations with no issues; approved next phase, 508 expected tests not explicitly confirmed. Add detached Core logical capture/restore (including historical allocated slots, ordered subscribers/attributes, pending and queued effects, full PCG32 state), with structural validation and exact continuation. Separate strict versioned Workbench .combat.json document with current and Reset states, custom recipe metadata, atomic file writes and session load; WPF open/save buttons. No hot execution/CopyFrom, GameData, Search, Console or Benchmarks changes. 54 new headless cases, 562 expected; Windows build/tests/GUI pending.

## 7.3a — interactive action analysis (candidate)
User confirmed 508/508 for 7.2a and 562/562 for 7.2b plus successful manual editor/snapshot tests. Fix Expect A Fight display name via shared humanization; IDs/serialization unchanged. Modeless WPF analysis window and detached Workbench adapter for restricted ISMCTS/PIMC and explicitly privileged MCTS Visits/Incumbent; configurable search caps/seed/rollout weight/worlds, all root action diagnostics, opt-in covered-action Visits fallback, user-confirmed apply only, revision/session guards and cooperative cancellation. No changes to Core, GameData, Search, Console, Benchmarks or snapshot schemas. 53 new headless tests, 615 expected; build/test/GUI pending user.


7.3a user validated: 615/615 tests and successful manual interactive GUI checks, no issues.

## 7.3b — automatic combat play (candidate)
Owner-thread Workbench CombatAutoRun, one-action/next-turn/end modes, actual decision cap and whole-run monotonic cooperative deadline, per-decision fresh search and deterministic independent seed schedule. Request identity added to detached reports. Explicit cancel, stale/external changes, missing/no-coverage recommendation, unsupported context and failures stop without further commits. Modeless WPF automatic controls and progress, historical executed recommendation, shared MainWindow action history/refresh path. 51 new headless cases (666 expected), build/test/GUI pending. Core, GameData, Search, Console, Benchmarks and schemas unchanged; no batch comparison or advanced diagnostic UI yet.


7.3b user validated: 666/666, automatic combat and additional manual GUI checks successful. Reported manual outperformance of strongest tested privileged search on two seeds; user requests defer search-strength work until after Phase 7.

## 7.4 — exact decision history and replay (candidate)
Bounded 256-decision Workbench timeline, exact private before/after world ownership, undo/redo/jump with monotonic revision, branch replacement only after successful transaction, explicit prefix pruning; actual manual/recommended/automatic provenance and diagnostic search settings. New strict versioned .replay.json stores exact retained origin/reset snapshot, actions and saved cursor, validates/reconstructs all actions in detached session before replacing live state. WPF timeline and replay open/save. Ordinary snapshot/recipe formats unchanged, engine/search unchanged. 55 new regression cases (721 expected), Windows build/test/GUI pending. Effect stepping and arbitrary manipulation deferred; next descriptive combat stats.


7.4 user validated 721/721 and manual undo/redo/replay GUI, no issues.
## 7.5 — foundational descriptive combat statistics (candidate)
Optional value-only Core ICombatMetricSink, default null, no state/event/RNG/rule changes; precise actual draw/paid play/autoplay/execution/damage/block/HP/energy/reshuffle observation. Workbench sparse per-decision accounting, opening/prefix/revision cursor, partial snapshot/replay coverage, per-definition/per-instance grouping and modeless statistics UI. 32 headless cases (753 expected), four counting-sink benchmark cases; compare unchanged baseline benchmarks 7.4 vs 7.5. Windows build/test/GUI/measurement pending. No fitness, GameData, Search, Console, existing benchmark/test source or file schema changes.
