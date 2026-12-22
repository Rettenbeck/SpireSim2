# SpireSim2 — 7.5 candidate
Data-oriented .NET 8 / C# 12 combat simulator for Slay the Spire 2, intended for fast lookahead. Ironclad: 85/85 singleplayer reference entries defined (normal/upgraded); five multiplayer entries deferred. User validated 205/205 tests in both 5.2g.3b variants. 6.1a validated by user: 211/211. 6.1b validated by user: 216/216. 6.1c validated: 222/222. 6.1d and 6.1e validated: 224/224 and 226/226. 6.2a validated: 231/231. 6.2b.2 validated: 237/237. 6.2c.1 validated: 243/243. 6.2c.2 validated: 246/246. 6.2c.3 validated: 251/251. 6.2c.4 validated: 262/262. 6.2c.5 validated: 276/276. 6.3a.1/6.3a.2 validated: 317/317. 6.3a.3 validated: 340/340. 6.3a.4 validated: 356/356. 6.3b.1 validated: 385/385. 6.3b.2 validated: 421/421. 6.3b.3 validated: 451/451. Game fidelity is not complete. 7.1 manual WPF client validated by user: 465/465 and successful GUI smoke checks. 7.2a editable scenarios validated by user (508/508). 7.2b exact combat snapshots validated by user (562/562). 7.3a interactive action analysis validated by user (615/615 and successful GUI checks). 7.3b automatic play validated by user (666/666 and successful GUI). 7.4 exact decision history and replay validated by user (721/721 and successful GUI). 7.5 descriptive combat statistics adds 32 headless cases (753 expected), Windows build/test/GUI and targeted performance checks pending.

Start with [AGENTS.md](AGENTS.md) and [PROJECT_STATE.md](PROJECT_STATE.md). See [architecture](docs/Architecture.md), [decisions](docs/DesignDecisions.md), [mechanics](docs/Mechanics.md), [verified rules](docs/VerifiedRules.md), [known issues](docs/KnownIssues.md), [coverage](docs/IroncladCoverage.md), [testing](docs/Testing.md), [benchmarks](docs/BenchmarkHistory.md), [roadmap](docs/Roadmap.md) and [changelog](docs/Changelog.md). Historical documents in docs/history are archival, not current instructions.

## Combat Workbench (Windows, 7.5)
```sh
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.Tests -c Release
dotnet run --project SpireSim2.Workbench.Wpf -c Release
```
See [Workbench guide](docs/Workbench.md) for functionality and manual smoke checks. WPF requires Windows and the .NET desktop targeting/runtime components. Tests reference only the headless Workbench project, not WPF; on non-Windows machines test the test project directly. The six built-in fixtures remain synthetic. The scenario editor supports decks/upgrades, starting resources, enemy stats, buffs and initial scenario JSON (see [ScenarioFiles](docs/ScenarioFiles.md)). Example in examples/ironclad-lab.scenario.json. Save/open exact current combat with original Reset checkpoint via separate .combat.json files ([CombatSnapshots](docs/CombatSnapshots.md)). Modeless action analysis with ISMCTS, PIMC and privileged exact MCTS, explicit apply/cancel and revision safety ([InteractiveSearch](docs/InteractiveSearch.md)); optional automatic real-action/turn/combat play with fresh searches and safety caps ([AutomaticPlay](docs/AutomaticPlay.md)). Undo/redo/jump and separate .replay.json exact-origin action timeline ([CombatHistory](docs/CombatHistory.md)). Live combat statistics for actual applied decisions ([CombatStatistics](docs/CombatStatistics.md)), optional simulator telemetry, no search fitness change. No live-game integration yet.

## Run
```sh
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*"
```
NuGet restore required. The reference workbook is in references/; its descriptions are summaries for v0.111.1, not a live game specification. Perfect-information reference DFS is implemented; not a fair live-game solver. See [SearchDesign](docs/SearchDesign.md). Do not equate passing tests with game verification.

Reference example: `dotnet run --project SpireSim2.Console -c Release -- --search`
Search benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*SearchBenchmarks*"`

Rollout benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*RolloutBenchmarks*"` (preserve `Rollout:` setup lines).

MCTS quality example: `dotnet run --project SpireSim2.Console -c Release -- --mcts`
MCTS benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*MctsBenchmarks*"` (preserve `MCTS:` and `MCTS root:` setup lines). Perfect information only.

Policy experiment: `dotnet run --project SpireSim2.Console -c Release -- --policy` (640 combats; CSV in working directory). Add `--quick` for 20-combat smoke run.


Phase 6.2b.2: `dotnet run --project SpireSim2.Console -c Release -- --pimc --quick` (36 combats), then omit `--quick` for 576 combats and `pimc-results.csv`. 237 expected tests.

Information policy comparison: `dotnet run --project SpireSim2.Console -c Release -- --information` (224 combats, D only). Add `--quick` for 14 combats, or `--all` for 896 combats across A–D. CSV filenames distinguish these options; reruns overwrite the corresponding file.


## ISMCTS diagnostics (6.2c.3, retained)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --information-diagnostics --quick
dotnet run --project SpireSim2.Console -c Release -- --information-diagnostics
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*Information*Benchmarks*"
```
Quick: 2 search configurations; full: 12 configurations, each with plain, timed and projection-enabled runs (36 searches plus warmups). No complete combat policy evaluation. The experiment checks exact deterministic agreement of search results across modes and writes three CSVs: information-diagnostics.csv, information-depths.csv, information-root-edges.csv (quick uses -quick suffix). Send all three full CSVs and both BDN reports; preserve Information primitives:, Information search: and WorldMean: setup lines if possible. No other benchmark rerun required. Benchmarks measure uninstrumented calls; stage times in the console are for diagnosis, not precise BDN measurements. From 6.2c.4 this experiment defaults to compact keys; add --reference-key for legacy string keys and separate -reference output filenames. No merging or normalization of actual search nodes/actions; see SearchDesign.


## Exact compact key comparison (6.2c.4, retained)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --information-key-comparison --quick
dotnet run --project SpireSim2.Console -c Release -- --information-key-comparison
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*Information*Benchmarks*"
```
Quick: 2 paired configurations; full: 12, 24 diagnostic searches plus warmups. The console enforces exact deterministic result and tree-statistics agreement with the legacy string path, and writes information-key-comparison.csv (quick uses -quick suffix). Historical 6.2c.4 experiment used fresh sampling in both modes; this is explicitly preserved for the comparison command. Raw reports in docs/history/6.2c.4. InformationPrimitiveBenchmarks Key = unchanged string; KeyCompactProbe = warmed scratch serialization/hash only; KeyCompactStore = probe plus owned payload copy. In 6.2c.5 Information = compact + reusable sampling; InformationClone = compact + fresh sampling (6.2c.4 default); InformationString = string + fresh sampling; WorldMean = unchanged PIMC baseline. Setup lines report both key sizes and exact search equality; save them once per configuration if convenient. No need to rerun other cases or full policy experiments. Do not equate the probe-only cost with the cost of retaining a new observation node.


## Reusable world sampling (6.2c.5)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --information-sampling-comparison --quick
dotnet run --project SpireSim2.Console -c Release -- --information-sampling-comparison
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*Information*Benchmarks*"
```
6.2c.5 validated: 276 tests; quick 2 paired configurations, full 12 (24 diagnostic searches plus warmups). Both modes use compact keys, identical roots/seeds/limits; exact result and tree statistics agreement enforced. Send information-sampling-comparison.csv and both BDN reports. Sample = unchanged fresh ownership contract; SampleReuse = warmed borrowed state + buffer; InformationClone compares full compact search with fresh sampling against Information (compact + reusable). 28 Information* cases, six added; 98 total, no need to rerun unrelated benchmarks or policy fights. The public Sample API still returns a separate owned state. Diagnostic command defaults to reusable; add --fresh-sampling for fresh worlds, output uses -fresh before -quick. No PIMC or key semantics change.

## Exact state identity and transposition diagnostics (6.3a.1 / 6.3a.2)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --exact-state-diagnostics --quick
dotnet run --project SpireSim2.Console -c Release -- --exact-state-diagnostics
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*ExactStateKeyBenchmarks*"
```
6.3a.2 validated: 317 tests. Quick: TargetSwap positive control, two matched plain/instrumented configurations; full: five roots (TargetSwap, D opening and controlled pending at seeds 50/51), two DFS depths 4/8 with 50k action cap and three MCTS iteration limits 600/6000/30000, 25 pairs. No full combat evaluations needed. Send exact-state-diagnostics.csv, exact-state-depths.csv and ExactStateKeyBenchmarks report. DFS budget column is depth; MCTS budget is iterations. Exact logical-world keys are privileged diagnostics only. No pruning or merging, no normalization, no changes to information search. Actual reached MCTS nodes exclude repeat replays, unreached allocated nodes and rollouts. Same-depth duplicates are possible reuse candidates, not saved actions; DFS cutoff and MCTS unexpanded nodes matter. More detail in SearchDesign. Four BDN cases (102 overall), measuring warmed key probe and payload store, not actual diagnostic table memory. Results archived in history/6.3a.2.

## Deterministic DFS transposition table (6.3a.3)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --dfs-transpositions --quick
dotnet run --project SpireSim2.Console -c Release -- --dfs-transpositions
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*DfsTranspositionBenchmarks*"
```
6.3a.3 validated: 340 tests. Quick: ProvenWin depth4 and TargetSwap depth8. Full: ProvenWin depth4, TargetSwap depths4/8 and D opening/controlled pending seeds50/51 depths4/6/8 (15 pairs). Action cap 50k for 4/8, 250k for depth6; no time cap. Complete bounded searches must agree exactly on status/fitness/path/cutoff existence. Equal-action-cap incomplete runs may progress farther with table; both incumbent paths replayed. Send dfs-transpositions.csv and DfsTranspositionBenchmarks report, optionally preserve DFS benchmark setup lines. Eight BDN cases (110 overall; TargetSwap4/8, DOpening4/6, plain/table). Table opt-in via SearchWithTranspositions, default Search unchanged. No MCTS or information-key use. Actual counters count visited/hit nodes and executed actions only, not virtual skipped descendants. No full combat measurement needed. Raw data and BDN results archived in history/6.3a.3. Table remains optional.

## Deterministic MCTS transposition graph (6.3a.4)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --mcts-transpositions --quick
dotnet run --project SpireSim2.Console -c Release -- --mcts-transpositions
dotnet run --project SpireSim2.Console -c Release -- --mcts-transposition-policy --quick
dotnet run --project SpireSim2.Console -c Release -- --mcts-transposition-policy
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*MctsTranspositionBenchmarks*"
```
6.3a.4 validated: 356 tests; 12 then-new BDN cases (122 at that phase). Tree = unchanged MCTS; Graph = optional SearchWithTranspositions. Quality exact DFS oracle per legal root action on Small/ProvenWin, 256 full rows (8 quick). Single search TargetSwap plus D opening/pending world50/51, search seeds123/124, fixed 600/6000/30000 iterations and 25/100/500ms (120 full rows, 4 quick). Full policy D world50–53 with matched search seeds123/124, 600/6000 iterations or 25/100ms per action, 64 fights (4 quick). Fresh search at each decision, root robust child/Visits; no incumbent execution. Fixed-time searches are cooperative, results and iteration counts can differ. These tests are privileged perfect-information comparisons only. Send mcts-transpositions-quality.csv, mcts-transpositions-search.csv, mcts-transpositions-policy.csv and MctsTranspositionBenchmarks report (quick runs have distinct filenames). BDN TargetSwap/DOpening/DPending at 6000/30000 iterations, tree vs graph, capture best. Graph.Nodes counts actually reached states; Tree.Nodes allocated child slots: not directly comparable. Key hits count shared successor links, not skipped actions. Raw data archived in history/6.3a.4. Graph stays opt-in; further transposition work deferred. See SearchDesign.

## Rollout strategy comparison (6.3b.1)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --rollout-strategies --quick
dotnet run --project SpireSim2.Console -c Release -- --rollout-strategies
dotnet run --project SpireSim2.Console -c Release -- --rollout-strategy-policy --quick
dotnet run --project SpireSim2.Console -c Release -- --rollout-strategy-policy
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*RolloutStrategyBenchmarks*"
```
6.3b.1 validated: 385 tests. Uniform unchanged baseline; Weighted voluntary EndTurn weight 1 and other legal actions 4; Mixed 50/50 per voluntary decision. Pending and forced choices uniform. New SearchWithRolloutStrategy API is opt-in ordinary fixed-world MCTS only. No graph, PIMC or ISMCTS changes, no new game rules. Four CSVs: rollout-strategies.csv (120 aggregate rows, A/B/C/D/controlled DPending, worlds 50–57, 1024 independent rollouts/row), rollout-strategy-quality.csv (384 rows, 2 small oracles × 4 budgets × 16 seeds × 3 strategies), rollout-strategy-search.csv (144 rows, four D opening/pending roots × 2 seeds × 6 iteration/time budgets × 3 strategies), rollout-strategy-policy.csv (384 C/D combats, 8 world seeds × 2 search seeds × 4 budgets × 3 strategies × 2 scenarios). Quick: 9 direct rows at 64 rollouts, 24 oracle rows, 12 search rows and 12 combats; separate -quick filenames. Full policy may take several minutes or longer. BDN RolloutStrategyBenchmarks (A/DOpening/DPending x 3 strategies, 9 cases, per rollout) and MctsRolloutStrategyBenchmarks (DOpening/DPending x 6k/30k x 3 strategies, 12 cases), 21 cases added, 143 at that phase. All raw results and normalized setup lines archived in history/6.3b.1. Weighted4 strongly improves D full policy; default remains Uniform for controlled comparison. Directional console timings; compare quality and throughput at equal iterations and time, not standalone win rate alone.

## Rollout weight sensitivity (6.3b.2)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --rollout-weights --quick
dotnet run --project SpireSim2.Console -c Release -- --rollout-weights
dotnet run --project SpireSim2.Console -c Release -- --rollout-weight-policy --quick
dotnet run --project SpireSim2.Console -c Release -- --rollout-weight-policy
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*RolloutWeightBenchmarks*"
```
421 validated tests. Five weights (1/2/4/8/16), positive integer weight for every non-EndTurn legal action vs voluntary EndTurn weight1. One exactly Uniform; four exactly historical Weighted; legacy Mixed preserved but not a sensitivity variable. Forced/pending/no EndTurn remain Uniform. Explicit RandomRollout(sim, weight) and SearchWithRolloutWeight(request, weight), ordinary deterministic tree only. CSV outputs: rollout-weight-direct.csv (400 aggregate rows, 1024 independent rollouts per row = 409600), rollout-weight-quality.csv (640 oracle runs), rollout-weight-search.csv (400 D opening/pending single searches, 100/600/6000 or 25/100ms), rollout-weight-policy.csv (960 C/D combat attempts, worlds50–65 x 2 search seeds x 3 budgets x 5 weights x 2 scenarios, 100/600 or 25ms). Known=50–57 and Fresh=58–65 relative to 6.3b.1. Quick: 30 direct rows x64, 40 oracle rows, 40 single-search rows, 40 combats, separate -quick filenames. Full policy may take minutes or longer. Optional higher-budget extension: `dotnet run --project SpireSim2.Console -c Release -- --rollout-weight-policy --extended` (640 further C/D combat attempts at 6000 or 100ms, separate rollout-weight-policy-extended.csv, not required initially; --quick also supported). BDN RolloutWeightBenchmarks: 15 cases (3 fixtures x 5 weights, batch256 reported per rollout), MctsRolloutWeightBenchmarks: 10 (DOpening/DPending x5, 6000 iterations), 25 added, 168 overall. Send four full CSVs and both HTML reports, optionally console setup lines Rollout weight benchmark:/MCTS rollout weight benchmark:. Search root visits/winning-sample counts, actual first-search / no-win-search counters assist diagnosis; no reward alteration. Compare paired outcomes across seed groups and budget; higher direct wins do not prove general policy quality. No new default, game rules or information-search changes in 6.3b.2. All seven reports archived in docs/history/6.3b.2. Weight16 preferred candidate.


## Restricted rollout weight comparison (6.3b.3)
```sh
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release -- --restricted-rollout-search --quick
dotnet run --project SpireSim2.Console -c Release -- --restricted-rollout-search
dotnet run --project SpireSim2.Console -c Release -- --restricted-rollout-policy --quick
dotnet run --project SpireSim2.Console -c Release -- --restricted-rollout-policy
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*RestrictedRolloutBenchmarks*"
```
451 validated tests (30 added); 32 new BDN cases (200 total). PIMC and ISMCTS take explicit request RolloutWeight (default1), use existing selector. No changes to information model, game rules or default. PIMC optional TotalTimeLimit is overall cooperative search-call budget, not per world; slices remaining time among remaining worlds; existing Limits.TimeLimit per-world API unchanged. WorldMean refuses recommendation if any root action lacks sample coverage in any requested world. Never label missing recommendation a defeat. Full CSV restricted-rollout-search.csv: 1088 searches (96 quick), D opening/pending, world50/51/66/67 x2 search seeds x17 configurations x4 weights. 600 PIMC3/6/15 worlds,6000 PIMC5/15/60,30000 PIMC5/60; 25/100ms PIMC5/15; ISMCTS shared tree at each budget. Full restricted-rollout-policy.csv: 1152 attempts (96 quick), C/D x8 worlds (known50–53, fresh66–69) x2 seeds0/1 x9 configurations x4 weights1/4/8/16. 600 PIMC6/15,6000 PIMC15/60,25ms PIMC5/15, ISMCTS each. Optional extended: `dotnet run --project SpireSim2.Console -c Release -- --restricted-rollout-policy --extended` (384 more actual fights at100ms PIMC5/15, ISMCTS; separate -extended.csv; quick48). Full policy can take tens of minutes or longer. Time limits cooperative, observation/aggregation overhead and timer resolution accounted for in reported elapsed; report missing coverage and completed iteration counts. BDN RestrictedRolloutBenchmarks (pending false/true x600/6000 x1/4/8/16 x2 methods; PIMC6x100/15x400 vs ISMCTS Visits); send both full CSVs, optional extended, HTML report and setup lines "Restricted rollout benchmark:" (one per config). Retain reference modes/default Uniform pending measured results; milestone wrap-up after validation.

6.3b.3 results: raw files and normalized 32 BDN cases in docs/history/6.3b.3; see its README for results, timed coverage caveats and historical parity. No source changes in validation archive. Milestone review completed; see updated Roadmap. No default changes.
