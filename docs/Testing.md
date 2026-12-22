# Validation
User reported 164/164 tests passing for 5.2f.2. No new code/tests in 5.2g.0; no local execution claimed. Tests cover simulator expectations, not proof of game fidelity. Run Release build/test and all benchmarks as in README. Test classes: State, Combat, Decision, Event, GeneralEffect, IroncladBasic, IroncladDynamic, IroncladManipulation, Power, ComplexPower, AutoPlay, Replay, FinalIronclad.

5.2g.1: added regression cases, corrected Howl expectation; not executed. Further edge-case coverage remains in KnownIssues. 5.2g.2: test-only validator for pile membership/uniqueness, valid owners/subscribers, no orphan Play at stable boundary, legal action enumeration, clone/copy independence and identical RNG trajectories. Seeded random legal action sequences with bounded steps, reproducible seeds and failure traces. Clone at pending decision and nested effect boundaries, compare observable state and future actions. Exercise terminal and buffer growth. Do not put validator in hot release path.

5.2g.3: repeat baselines on same machine, warmed buffers, compare allocation and latency, profile actual hot paths. Benchmark reset CopyFrom included in action cases; Clone is expected to allocate. Microbenchmarks are not complete combat/search throughput. Record environment and raw output when available.

5.2g.1 validation fix: user reported 172/174 passing on Windows; CrueltyDamage expected 189 instead of 190 (floor(6 * 1.75) = 10), and HowlReturnsToDiscard ignored the initial exhaust counted by CreateCard/MoveCard after StartCombat. Corrected both tests; Howl checks unchanged combat exhaust count across both turns. No production code changes. Corrected candidate subsequently validated by user: 174/174; all 20 benchmark results recorded.

## 5.2g.2a
13 new cases (187 total, user validated): eight fixed PCG seeds, up to 100 legal actions each; pending replay branching; stepwise nested exhaust reactions; growth/tombstones/shrinking CopyFrom; victory and defeat cleanup. CombatStateAudit checks public state, legal enumeration vs IsLegal and prefix contract, ordered piles/subscriptions/effects, all defined sparse attributes, creature/card/owned data and three RNG streams without advancing them. Tests compare sibling state after mutation and reuse destinations. Random failure includes seed and action trace. No production changes; user subsequently reported all 187 passing. Structural checks do not certify game timing. Run full Release suite; benchmark rerun optional for test-only phase.

## 5.2g.2b
Five new cases in EffectOrderAuditTests: mandatory/optional sequential exhaust with draw reaction and clone; new listener exclusion; Cascade sequential finalization; Replay dead target with untargeted block. User validated 192/192 and supplied all 20 benchmarks.

## 5.2g.2c
Eleven new cases in CrossMechanicAuditTests; 203/203 user validated. Fatal retaliation victory/defeat/block and non-last enemy; synthetic damage then block; dynamic overrides; Unmovable replay; PenNib/Juggling replay; Juggernaut and Thorns; Pillage/Hellraiser. Synthetic card tests order only, not Fisticuffs formula. Run full Release tests and benchmarks.

## 5.2g.3a
Benchmark-only changes; 203 tests unchanged. 42 new cases, 62 total. Run Release tests and benchmark filters in PerformanceAnalysis.md.

3b: two enemy-index tests (growth/deletion/copy and zero-HP legal target order); audit independently compares index to full scan. User validated 205/205 in both variants.

## 6.1a
Six DFS tests: known optimum and root preservation/replay, action budget, depth cutoff, cancellation, terminal root, deterministic repeat. 211 expected at delivery; subsequently validated below. Two SearchBenchmarks cases; preserve Search: setup output.

6.1a subsequently validated by user: 211/211, console result and both benchmark cases.

## 6.1b
Five new facts: independent uniform selection and root audit, zero limit/cancellation, terminal root normalization, pending selection and buffer growth/reuse, multi-action manual replay across seeds. 216 expected; not run by author. Run full Release suite and RolloutBenchmarks; preserve Rollout: setup lines.

6.1b user validated 216/216, both rollout benchmarks, no measured allocation.

## 6.1c
Six new facts: unique optimum/accounting, exact multi-action comparison across seeds, deterministic statistics, cutoff without reward, budget/cancellation/terminal root, pending selection and wide action buffer. 222 expected; not run by author. Run full Release tests, console --mcts, and MctsBenchmarks (four cases). Preserve Exact:, Quality:, MCTS: and MCTS root: lines.

6.1c validated by user: 222/222.
## 6.1d
Two new facts: multi-decision replanning and deterministic replay/root preservation; random baseline equivalence and incomplete action limits. 224 expected. Run Release tests, then --policy --quick and --policy. No new BDN cases.

6.1e: expected 226 tests. Run console --diagnostic --quick then --diagnostic; collect diagnostic.csv and diagnostic-actions.csv. Replay validation throws on mismatch. Full experiment is substantially longer than 6.1d; eight seeds per combination chosen to limit cost. No new BDN cases.

6.2a adds five observation tests: hidden-order/RNG invariance with same sampling seed, known-position and visible-state preservation, six reachable permutations, snapshot/sample independence, invalid knowledge and unsettled-root rejection. Expected 231 tests; not run by author. Existing 70 benchmark cases unchanged. No statistical uniformity certification or full information-leakage proof.


## 6.2b
6.2b adds three facts: unique optimum and accounting for both aggregations, hidden-state invariance, missing coverage and cancellation. Expected 234 tests; not executed by author.


## 6.2b.2
6.2b.1 user validated 234/234. 6.2b.2 adds three facts: pending Burning Pact continuation and hidden-order invariance, full policy from pending root, explicit missing recommendation and action cap. 237 expected, not run by author. --pimc --quick before full --pimc; send CSV.

6.2b.2 user validated 237/237. 6.2c.1 adds six InformationSearchTests (243 expected): hidden key invariance and reveal separation, visible counter/attribute distinction, unique optimum and accounting, hidden-root search invariance, pending root and incomplete/cancelled samples. Run Release suite; no benchmark rerun required yet. Not compiled or run by author.

6.2c.2: InformationPolicyTests covers both recommendation modes through a pending Burning Pact decision, accounting, root preservation, empty budget, action limit and invalid tree count. Expected 246 tests. Run --information --quick before full comparison.


6.2c.2 validated by user: 246/246, archive D CSV.

## 6.2c.3
Five InformationDiagnosticsTests (251 expected): deterministic plain/timed/projected equivalence and root audit with duplicate-card draw outcomes, terminal/cutoff/cancelled/zero-budget accounting, separation of ID vs hand-order differences with discard/upgrade/attribute guards, exclusion of card ownership/listeners and suspended contexts, pending-root mean recommendation equivalence. Console also checks all three runs match (except elapsed time) and validates counter identities. Six primitive and eight full-search BDN cases (84 total); run only new cases and the full test suite. No SDK available to author; tests and BDN not executed locally. Quick smoke run precedes full diagnostic run. More realistic fights deferred; no claim that diagnostic equivalence implies safe semantic merging.


6.2c.3 user validated 251/251 and supplied all requested CSVs, archived with setup output.

## 6.2c.4
11 new CompactInformationKeyTests (seven facts, four theory cases; 262 expected): independent transformation of original string token stream including visible counters/creatures/cards/owned entities/tombstones/attribute presence and event subscriptions; pending and unsupported context; hidden-order/RNG invariance and reveal separation; frozen key independence across scratch reuse/growth/shrink; forced same-hash unequal keys and used-length equality; seeded legal trajectories; paired reference/compact search with both root contexts and recommendation modes; cutoff/cancellation/zero budget and invalid key mode. Existing tests run on compact default; reference still available. Full console pair checks root results and tree statistics across 12 configurations. Benchmarks produce same-build reference/compact BDN performance and memory; 22 Information* cases, 92 total. No local SDK, validation pending.


6.2c.4 user validated 262/262, all 22 BDN cases and 12 comparison configurations archived; complete agreement with prior rows across all common outcome/work fields.

## 6.2c.5
14 new WorldSamplingTests (six facts, eight theory cases; 276 expected): compare full logical states/RNG vs owned fresh samples at four knowledge levels, incl noncontiguous known positions; draw-buffer growth/shrink incl empty/single card, stale-entity/attribute reset; independent workspaces/snapshot despite mutation, subscriptions/deletion and buffer growth; hidden-order/RNG invariance with known slot; pending -> completed trajectory and resampling; short scratch validation; paired search results and structural diagnostics for both key types, both recommendation modes and both root contexts; empty/cutoff/cancel/invalid sampling mode. Console paired comparison across same 12 prior configurations. BDN SampleReuse and InformationClone, 6 added, 28 Information* cases and 98 total. .NET SDK not available locally, tests/measurements pending. Do not infer warmed zero allocations for arbitrary trajectories or prove equivalence of hidden states from these tests.

## 6.3a.1 / 6.3a.2
6.2c.5 validated 276/276, raw metrics archived. 41 new exact-key/diagnostic cases (34 + 7, 317 expected): clone/copy/spare capacity, frozen scratch/hash collision, RNG streams, all pile orders, individual player/creature/card/owned fields, attribute presence/order/undefined value, typed cursors/tombstones, subscriptions, suspended effect targets and pending continuation, real equal target-swap histories and different discard order, precombat/terminal, depth and MCTS replay accounting, positive DFS control, paired MCTS results incl best trace/ties, storage cap, limits/cancel/terminal. New four BDN cases probe/store on D opening/pending, 102 total. Full diagnostic experiment checks exact baseline work/result and accounting. No .NET SDK, execution pending.

## 6.3a.3
6.3a.2 validated 317/317, raw diagnostics and BDN archive. 23 new DfsTranspositionTests cases (340 expected): proven win and identical first witness with positive hits; completed bounds including zero-depth/no terminal and cutoffs; capacities 1/4/20; fixed action budgets 0/1/5/50/100 with abandoned ancestors and fresh call; finishing a bound exactly at reduced action cap; cancellation and zero time; terminal root; incomplete reservation vs same world different depth; scratch growth and full-cap hits; forced collision; pending root and different pure evaluators, invalid cap. Replay terminal witnesses and compare full bounded status/fitness/path/cutoff existence. Console 15 pairs, BDN eight cases (110 total). No SDK available; execution pending.

6.3a.3 validated 340/340 by user; 15 paired console rows and eight BDN cases archived.

## 6.3a.4
16 new MctsTranspositionTests cases (seven facts, nine theory cases; 356 expected): real simulator diamond and shared outgoing rewards vs isolated incoming edges; exact repeats in separate depth layers, forced hash collision; full cap, scratch growth, RNG differences; zero-cap reference equality for both tie modes and pending/normal roots; positive hits and deterministic graph with replayable witness; capacities 0/1/5; unique optimum and terminal root; incomplete samples may link without visit/reward; cancellation, limits, invalid input; wide legal buffer/pending root. Validate state independence, cap/accounting and actual terminal trace. Console runs exact small per-action oracle, paired single search and full D policy with fixed iterations/time. 12 BDN cases (122 total). SDK unavailable, compile/tests and performance measurements pending.

6.3a.4 validated 356/356, all four raw result files archived in history/6.3a.4.

## 6.3b.1
29 new RolloutStrategyTests (one fact and 28 theory cases; 385 expected): deterministic observed selection distributions for all strategies, exact ticket mapping/RNG with nonfirst EndTurn and actual weighted one-action rollout vs independent ticket calculation, forced and pending uniform RNG incl optional finish, replayable complete/limited legal rollouts and reuse of workspace under both contexts, wide buffer growth and shrink to actual pending context, exact default-vs-explicit-Uniform MCTS result equivalence across root contexts/tie modes, deterministic weighted/mixed MCTS and best-witness replay, no fabricated reward or RNG draws on limits/cancel, terminal-root reward, invalid strategy even with zero iterations. Previous independent uniform rollout tests remain unchanged. Console standalone, exact small oracle, full single-search and C/D policy comparisons; validate accounting and replay. BDN 21 new cases (143 total), SDK unavailable; execution pending.

6.3b.1 validated 385/385, six source files plus 21 deduplicated setup rows and normalized BDN archive history/6.3b.1. Historical Uniform all checked common deterministic fields equal.

## 6.3b.2
36 new RolloutWeightTests (one fact + 35 theory cases; 421 expected): exact independent ticket mapping and RNG plus distribution and positive support at weights1/2/4/8/16 incl nonfirst EndTurn, forced and pending uniform RNG incl optional finish, actual one-action rollout with independently calculated expected result and RNG, exact legacy Uniform/Weighted4 vs new weight APIs for both root contexts and tie modes (full trajectories and MCTS results), deterministic 2/8/16 MCTS with legal replayable best witnesses and root immutability, nonpositive weights rejected even at zero iterations, checked ticket overflow leaves RNG unchanged, cutoff/cancel/time-limit accounting. Existing tests incl Mixed unchanged. Console low-budget signal counts, exact reference and paired known/fresh policy. BDN 25 new cases (168 total). SDK unavailable locally; tests and timings pending.


6.3b.2 validated: user confirmed 421/421; seven reports and setup values archived in history/6.3b.2; exact historical deterministic overlap for both reference weights.

## 6.3b.3
30 theory cases in RestrictedRolloutWeightTests (451 expected): 8 PIMC independent weighted-tree aggregate/ref + hidden-world invariance; 8 ISMCTS deterministic hidden variants/compact/string/fresh/reuse/diagnostics comparison; 4 forced-pending leaf cases with independent RNG ticket prediction for each weight; 6 actual policy pending/root/accounting and weight1 legacy comparison; 2 invalid weights; 2 zero total deadline, action/trajectory cap, cancellation, strict coverage and explicit missing result. 32 new BDN cases (200 total). Full restricted search and policy CSVs, optional timed extension; known/fresh and fixed iteration/time. SDK unavailable locally; compilation/execution pending user.

6.3b.3 validated: user reported451/451. All four raw files and setup lines archived, 1088 single searches,1536 actual policy attempts, all fixed budgets complete. 43 actual missing recommendations (all timed PIMC15; not losses). Historical Uniform24 paired deterministic outcomes exact. No test source changed in validation archive.


## 7.1
14 headless WorkbenchTests (6 fixture+view parity cases, 2 direct-engine sequence/reset parity cases, 6 facts: suspended selection, draw/debug nonmutation + detached copy, targeted identity + illegal rejection, defeat, victory, load/failure/reset). Expected total 465, pending actual Windows execution. Existing 451 were user validated on the unchanged core/search baseline. WPF is not referenced by tests. Build complete solution and run tests via `dotnet test SpireSim2.Tests -c Release`. Manual smoke checklist in Workbench.md. No BDN rerun required: Core, GameData, Search, Benchmarks and Console source unchanged; new projections only occur in client. No measured UI responsiveness or local build claimed.


7.1 validated: user reported all 465 tests passing and successful, intuitive WPF client operation including DPending/Burning Pact. No engine/search changes.

## 7.2a
43 added headless ScenarioEditorTests cases (5 template parity, 2 JSON deterministic continuation, 7 facts including catalog, ordered deck/stats, opening overrides, terminal opening isolation, recipe ownership/reset, pending fixture rejection, real file save/load and invalid save, 20 rejected recipe cases, 9 strict JSON cases = 43). Validated 508/508 and manual GUI by user. No WPF dependency in tests. No benchmark rerun because engine, GameData, Search, Console and Benchmarks unchanged. Smoke tests in Workbench.md. Existing 465 tests retained.


## 7.2b
54 new headless CombatSnapshotTests cases (44 InlineData cases + 10 facts), validated 562/562 and GUI by user. Built-in and custom pending continuation/reset, exact logical keys, actual current and initial JSON round trips, terminal outcomes, tombstones and future slot allocations, attribute/subscriber order, three PCG streams, effect-by-effect replay and reactions, Cascade nested reservation, upgrades, dead historical targets, generated cards/reshuffle, queued event payload, file atomicity, strict schema/member presence and malformed load isolation. Engine execution, GameData, Search, Console and Benchmarks unchanged; no benchmark sweep required. Author no .NET SDK; user ran build/tests and GUI successfully. Windows smoke checklist in Workbench.md.


## 7.3a
53 additional headless WorkbenchSearchTests cases (46 InlineData cases + 7 facts), expected total 615. Six-mode tiny exact recommendation/explicit application, parity against existing engines on DPending, restricted hidden-order/RNG invariance even with debug reveal, pre-cancelled and action-cutoff no-reward cases, detached worker and revision invalidation across action/reset/load/custom/snapshot, foreign result rejection/failed load isolation, unsupported nested selection explicit refusal, strict PIMC/no recommendation plus opt-in coverage fallback and deterministic ties, split budget, settings validation, card naming. No engine/search changes, no benchmark sweep required. User validated 615/615 and interactive smoke. See Workbench.md.

## 7.3b
51 additional headless WorkbenchAutoPlayTests cases (45 InlineData + 6 facts), 666 expected. All six modes, no mutation before commit, real-action/turn/terminal stops, DPending, multi-decision parity against explicit fresh search plus transactional apply, no terminal sample, strict/fallback coverage, external revision and request-identity mismatch, explicit/token/worker cancellation, worker faults, unsupported pending, independent seed wrap, monotonic injected-clock whole-run deadlines and per-search clamping, limits validation. Fixed iteration seeds for parity; no wall-clock performance threshold. Author cannot run .NET/Windows GUI; build, tests and manual smoke pending user. Core/Search unchanged; no benchmark sweep required.


7.3b validated by user: 666/666, automatic combat and additional manual UI checks passed.

## 7.4
55 additional headless WorkbenchHistoryTests cases (49 InlineData + 6 facts), 721 expected. Exact logical-state/typed cursors and RNG parity across all six fixtures and navigation; fresh re-execution after undo of random generation/targeting/reshuffle; pending and nested/synthetic optional decisions, branch truncation only on successful new commit; terminal undo/redo; replay cursor, retained capacity/omitted prefix and original reset checkpoint; manual and search/automatic provenance; stale results even after return to identical state; auto stop on undo; reset/load/snapshot clearing and detached DTOs; malformed replay including illegal redo suffix, strict JSON and atomic save. No local SDK/WPF; user build/tests/GUI pending. No new engine/search benchmark suite.


7.4 user validated 721/721 and manual GUI without issues.
## 7.5
32 additional headless CombatStatisticsTests cases (19 InlineData + 13 facts), 753 expected. Exact logical state and RNG parity with null vs recording sink on six fixtures; opening/innate/listener draw, unread deck, no-draw, actual damage/overkill/block, Barricade, energy/reset/override/X cost, replays/autoplay, pending and unattributed effects, fatal retaliation/Feed, search isolation, automatic action/undo/branch, history prefix, partial recovery, failed load, upgrades. No local SDK/WPF. Four CombatMetricBenchmarks cases; unchanged baseline filters documented in CombatStatistics.md. A null sink adds no telemetry allocations by design but throughput must be measured, not inferred.
