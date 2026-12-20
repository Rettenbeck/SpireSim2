# Known issues and open assumptions
## P0 — current validation and assumptions
- Engine 3b validated by user: 205/205 for both variants. Latest validated search baseline 6.3b.3: 451/451. 7.1 Workbench validated: 465/465 and working WPF client; 7.2a candidate expects 508, new Windows validation pending.
- Unmovable assumptions: zero gain does not consume; mid-turn additional stacks increase quota; replay is a separate execution. Evil Eye split applies Dexterity to each gain (not independently game-confirmed). Rage excluded explicitly. Replay tested in candidate; nested execution audit remains incomplete.
- NextFreeAttack on free autoplay remains unconfirmed; current consumption retained. X and star payment rules confirmed. Additional cost/replay interactions require validation.
- Character pools use player DefinitionId; 0 Ironclad, unregistered character returns empty (no generation). Regent pool not available. Workbook name sets audited, no live-game validation.
- Flame Barrier shares Thorns handler; attack flag now excludes raw damage (e.g. Juggernaut); exact non-attack game semantics not independently confirmed. Colossus expiry ordering still subject to TurnStart audit.

## P1 — 5.2g.2 correctness audit
- Terminal cleanup still drops pending reactions/played events except synchronous Feed and fatal Thorns; general reaction timing, multiple retaliation sources and minion exclusions unknown.
- TurnStart subscriber snapshot before draw may miss newly added powers. Selection continuation ordering corrected and validated in 5.2g.2b. Audit nested events and Cascade finalizers, replay dead-target non-target effects, PenNib/Juggling timing.
- Dynamic absolute overrides now applied at resolution; targetless preview still uses hardcoded specialized IDs. Pillage/Hellraiser simple nested draw tested in candidate; more complex cases remain.
- ExhaustBatch/Stoke snapshot IDs; reactions moving/deleting queued cards need tests. Direct creation in combat requires RegisterEntity. Status/Curse playability type-level only.
- Enemy AI fixed attack; enemy/pet powers, Artifact, generic debuffs, full relic/potion coverage, atomic multiselect/random offers not implemented. Hologram and non-Ironclad prototype cards not live verified. Havoc empty draw, Brand no selectable card, exact rounding and temporary strength timing open.
- Search only models restricted hidden information; automatic knowledge tracking and strategy fusion remain open. Perfect-information references intentionally use privileged information.

## P2 — performance
Regular simulation 323.6 ns (5.2e.1) to 401.4 ns (5.2f.2); cause not profiled. Broad latest slowdown may include measurement environment. Compare same machine/build and profile before optimizing. All measured non-Clone paths 0 B after warmup, not guarantee for buffer growth or arbitrary states.

5.2g.2a validator checks public logical state, not private buffer capacities or completeness of event registration against definitions. Pending reaction snapshots may legally reference deleted listeners; do not require all effect IDs to be alive. Terminal structural cleanup tests do not certify terminal reaction semantics. Seeded decks are bounded samples, not exhaustive card coverage.

5.2g.3a: AreaMultiHit +53.5% and SimulationRun +23.6% vs 2b; cause not isolated. See PerformanceAnalysis.md.

- Cascade has an early reserved finalizer for terminal cleanup and a later immediate finalizer; older effect normally no-ops outside Play. Potential stale finalizer if same entity re-enters Play is unverified. No change.
- Tombstone scans remain in CopyCard, deletion and other operations; CopyFrom copies historical slots. Profile actual search before further indexing.

6.1b: incomplete rollouts have no fitness; MCTS cutoff treatment remains to be decided. Uniform random may end turns early and undervalue complex synergies. Hidden worlds are not sampled yet.

6.1c: stop on first incomplete trajectory; no fabricated reward, but early termination may bias completed samples. Uniform rollout yielded 0/256 wins in three-enemy benchmark; MCTS subsequently found winning trajectories in this fixed world. MCTS mean is not exact branch value. Tree allocates per call, no memory cap beyond iteration/action limits, no transpositions, no hidden-world sampling. Time limit cooperative. 6.1c validated by user; 6.1d evaluation pending.

6.1d validated. C fixed world shows suboptimal finite-budget convergence; deterministic first-action ties favor EndTurn. 6.1e diagnoses without changing defaults. PIMC aggregation does not eliminate strategy fusion; compare visits and per-world means empirically.

6.2a observation scope: only unknown draw order and future RNG are modeled. Pending decisions, knowledge updates, hidden card identities/attributes, correlated draw constraints and uncertain enemy intents are not supported. The sanitized snapshot is not a general security boundary; caller must supply legitimate knowledge and independent seeds. No fair live-game policy implemented yet.


## 6.2b
PIMC is susceptible to strategy fusion; unequal completed world budgets can bias visit sums. Mean mode abstains when any action lacks coverage in any requested world. Pending decisions and automatic observation history remain unsupported.


## 6.2b.2
Restricted pending support now available for simple visible selections only; other suspended contexts still rejected. No automatic knowledge history. PIMC evaluation is a synthetic experiment, not full live-game support. Eight world seeds and two search seeds are a small paired sample; equal iterations do not imply equal wall time.

6.2c.1: observation keys omit future RNG and draw order, but rely on existing visibility assumptions. No automatic knowledge tracker, intermediate observation trace, or semantic ID normalization. Unsupported pending contexts use random rollout within search. Exact string keys and fresh samples allocate; throughput and memory unmeasured. No analytic strategy-fusion regression yet; current tests cover key separation, hidden-root invariance, deterministic optimum, pending root and cutoffs.

6.2c.2: comparison uses equal requested iterations rather than equal time, no isolated allocation or peak-memory measurements. Fresh seeds reduce tuning bias but only eight actual worlds per scenario. Existing restricted observation assumptions unchanged.


6.2c.3: previous D comparison shows ISMCTS improves from 6k to 30k but costs about 3.7–4.0x PIMC WorldMean per decision at the same requested iteration budgets. New diagnostics do not fix those costs. Projection equality is a deliberately narrow sibling-outcome comparison, not equivalence of actions, legal future transitions, information history, known top slots, RNG-consumption or shuffle order. Refuses pending/card-referencing contexts; does not merge discard/exhaust ordering, differing attributes or non-card identities. It cannot measure redundancy across distinct parent actions/histories or ID-dependent effects not represented by the restricted key. No change to key semantics in actual search; user measurements confirm string key cost/allocation bottleneck (history/6.2c.3). Terminal and cutoff behavior unchanged. No hard real-time equivalence for time-limited runs with diagnostics enabled.


6.2c.4: new compact keys target allocation and formatting cost only. Both serializers must be kept in sync as visible fields change; current tests compare transformed legacy token streams and complete deterministic search statistics, not full live-game information correctness. No normalized card identity, hand or discard order, exact-world state keys, transpositions, automatic knowledge tracking, additional game rules or peak-memory measurements. Key probe is borrowed until next write; never persist it directly. Hash collisions require exact token comparison. 6.2c.4 user verified ~2x full-search speedup and 76–78.3% fewer allocations. Fresh world allocation remained as a separate bottleneck. Cooperative time limits can differ between implementations.


6.2c.5: reuse aims to remove warmed per-world allocation; initial state/scratch buffers and growth on newly visited trajectories or observations can still allocate. User verified 15.1–20.6% lower full-search time, 59.5–62.7% lower allocations; primitive warmed 0 B. SampleInto does not change O(n²) raw pile moves; no new Core API. Workspace not thread-safe/reentrant; borrowed state valid until next sample, never retain it, and no new evaluator retention contract. Public Sample remains independent. PIMC left on fresh worlds for an unchanged baseline; only ISMCTS changes default. Time/cancellation stops can differ due to timing even when fixed-budget results agree. Semantic normalization, lazy tree optimization, transpositions and larger fights remain separate work.

6.3a.1/6.3a.2: exact-world identity within a fixed immutable simulator, not persistent protocol or identity across definition versions. Keep serializer synchronized with every new state field (incl PCG and effects) and audit future mutable state. Conservative attribute ordering and typed cursors may miss semantic equivalences; no sorting, ID remapping, or hidden-info normalization. Probe borrowed until next write. Diagnostics consume time/memory and cap tracked histories (default 100k); report truncation. Same-depth duplicate includes terminal/cutoff/unexpanded nodes; across-depth duplicates do not establish cycle or equal bounded continuation. No measured subtree savings, search merging, graph cycle detection or quality improvement yet. Time-limited runs can differ due to diagnostic overhead. Exact key must never be used to guide hidden-information choices.

6.3a.3: only deterministic DFS optional table within one call, same exact state AND remaining depth. No across-depth dominance, cycles solved only by existing finite depth, no graph/MCTS integration, no hidden-information use. Evaluator must be deterministic and state-based, pure and independent of history except encoded state; no reuse across calls. Table capacity limits entries including active reservations, not actual bytes; full table continues ordinary search on miss and still uses completed hits. Exact key work/allocation may outweigh savings for small or low-duplication roots; validated results workload-dependent; no default enablement. Complete bounded traversal with depth cutoffs is not proof of optimal full fight. Skipped subtree cutoffs/terminal results already observed, counter values count actual work not logical full tree size. Fixed action bounds may produce different results due to further search progress; wall-clock/cancellation comparisons not guaranteed. No extra rules.

6.3a.4 validated (356 tests): shared MCTS outgoing policy and independent incoming edge statistics only in a fixed exact world at same depth. Not a proof/terminal-result cache, not a fully general graph UCT convergence claim, no cross-depth merging or semantic normalization. Different search histories change rollout/exploration and can improve or degrade recommendation quality at equal iterations; table overhead can reduce iterations under time budgets. Memory cap counts retained keys, not total nodes/edges or actual bytes. Reference allocated nodes and graph reached states are distinct counters. No reuse across decisions/worlds, no simulator-state caching, no PIMC or ISMCTS change. Measured quality not conclusive and BDN overhead higher; keep optional, re-evaluate on bigger scenarios later. No new game rule assumptions.

6.3b.1 validated (385 tests): simple voluntary EndTurn bias only, no game-specific decision evaluation. More card plays can lengthen rollouts or be harmful; target multiplicity still biases action sampling by number of legal targets, no exhaustion/HP/energy strategy or hidden-state logic. Weighted/Mixed have positive support over all legal choices; Weighted4 validated strong gains in current simplified D, not a general optimum. Pending remains uniform deliberately. More wins in standalone rollouts or simulated MCTS samples do not imply better actual search policy. Only privileged ordinary deterministic tree opts in; PIMC/ISMCTS and graph integration must be evaluated separately. No new rule claims. Time-limited runs are cooperative, so compare paired quality and work rather than exact iteration count.

6.3b.2 validated: parameterized positive integer bias only; weights1/4 preserve exact reference behavior, larger weights tested on simplified fixtures; w16 preferred, not general optimum. Int32 ticket bound checked; extremely large weights with many legal actions can throw (no wrap/zero weights). Forced/pending remain uniform, no state-aware card or target scores. Current simplified deck/enemy model may favor energy use; this is a hypothesis, not a confirmed universal game rule. Fresh seeds are new to rollout comparison, not new gameplay. Compare paired results (same worlds across modes/budgets) and actual full-policy HP/wins; signal counters measure found victories, not necessarily actionable optimal recommendations. No default change; restricted integration in 6.3b.3 remains opt-in pending measurement.


6.3b.3: PIMC whole-call deadline is cooperative, not hard realtime. WorldMean may give no recommendation under short time slices/too many worlds (strict coverage retained; observed PIMC15 failures34/128 at25ms and9/128 at100ms, PIMC5 3/128 isolated timed searches); actual evaluation terminates with MissingRecommendation, no fallback. Distinguish incomplete iterations and missing coverage from losses. Observation creation outside search deadline and final aggregation overhead; measured actual timings are directional. Weight16 validated strongly in restricted simplified scenarios; no universal optimum; no default change. PIMC determinization strategy fusion and ISMCTS observation fragmentation limitations remain. Larger realistic content scheduled after Workbench/basic statistics; nested MCTS reference deferred until richer fixtures.

Future live adapter needs explicit budget/coverage fallback design and separate validation; never silently change strict WorldMean or classify missing as defeat.


## 7.1
- 7.1 WPF manual client validated by user; 7.2a adds editable synthetic scenarios and initial recipe JSON. No running-combat snapshot, live-game adapter, solver or analytics yet.
- Printed card costs and raw effect tuples are definition metadata, not modified-cost or calculated-damage previews; legal actions are authoritative. Enemies display fixed base attack, not final damage or realistic AI. Hidden draw order toggle is privileged debug display only; no live information-fairness claim for the UI.
- Manual action history is a bounded display, not lossless replay. Scenario reset restores the exact initial started state; controlled DPending intentionally resets to an interrupted card, not to before combat. Future statistics and serialization must handle these boundaries explicitly.


## 7.2a
- New WPF editor/codec not built/run by author (SDK/Windows GUI unavailable). Strict scenario format is versioned to the current definition set, not actual game save data. No arbitrary foreign definitions, relic/potion imports, generated encounter behaviors, mid-fight edits or lossless runtime snapshots.
- Starting buffs are raw pre-existing entities with amounts only; no prior card execution, per-buff historic attributes, or dynamic provenance. Turn-start reactions may change/expire them, and Innate affects exact opening order. Resource overrides are intentional lab-only once at normal resolved opening; not a new game rule. DPending cannot be exported as a pre-combat recipe; edit ordinary D instead.
- Caps (500 deck cards, 16 enemies, HP/modifier limits, 1 MiB JSON) are Workbench authoring bounds, not simulator/game limits. Valid recipe validation does not guarantee every possible subsequent action succeeds or that game rules match. Starting effect-chain errors leave active state unchanged. JSON saves initial setups; current combat storage and exact continuation are 7.2b.
