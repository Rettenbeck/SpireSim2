# Benchmark history
See BenchmarkHistory.csv for recovered user-reported means and allocations, normalized to ns. Missing measurements are omitted, not zero. Historical values reconstructed from available conversation summaries and original docs; raw reports and complete error/SD/environment metadata not available for all phases. Windows, .NET SDK 10 / runtime 8.0.34, AVX2 reported previously; exact CPU/OS and per-run settings not recovered. Preserve raw reports in future. No new measurements in 5.2g.0.

Previous 5.2f.2: Clone 20/40/80 653.7/771.3/1011.5 ns, 2920/3840/5680 B; CopyFrom 218.6/282.1/389.1 ns; Simulation 401.4 ns; Event 705 ns; AreaMultiHit 745.7 ns; NestedEventChain 1090.3 ns; ReplayAttack 1044 ns; AutoPlayReshuffle 2638 ns. All measured non-Clone cases 0 B. Broad slowdown versus 5.2f.1 may include environmental effects; no causal profiling yet. See archived original history for provenance.

Latest validated baseline 5.2g.1-fix1 (user report, 2026-12-01): all 20 cases in CSV; error, SD and reported Gen0 preserved in history/BenchmarkResults-5.2g.1.csv. Clone 20/40/80 575.0/743.8/921.0 ns, 2928/3848/5688 B; CopyFrom 206.2/270.5/376.8 ns; Simulation 369.6 ns; Event 684.9 ns; AreaMultiHit 720.6 ns; NestedEventChain 1052.6 ns; ReplayAttack 976.2 ns; AutoPlayReshuffle 2467.1 ns. All non-Clone cases 0 B. No causal inference from cross-run improvements. Current run environment not supplied. 5.2g.2a test-only, no new measurements.

Latest validated baseline 5.2g.2b (2026-12-01): 20 cases; raw seven reports in history/5.2g.2b, normalized CSV in history/BenchmarkResults-5.2g.2b.csv. Simulation 349.8 ns; all non-Clone cases 0 B. User reports variable laptop power (battery vs AC) and concurrent light tasks in historical measurements. ComplexStateClone SD 124.53 ns; CopyModifiedCard SD 11.44 ns. No causal inference; repeat baseline and candidate on AC, same power mode, idle machine, preferably adjacent runs.

Latest validated baseline 5.2g.2c (2026-12-02): 20 cases, raw reports in history/5.2g.2c, normalized CSV in history/BenchmarkResults-5.2g.2c.csv. Simulation 432.4 ns, AreaMultiHit 1099 ns; all allocations unchanged. See PerformanceAnalysis.md.

5.2g.3a validated 2026-12-04: 62 cases, raw reports and normalized CSV in history. AreaMultiHit 1092 ns; SimulationRun 460.9 ns; Tombstone LegalActions 560.6 to 10535.1 ns; trajectory 5283/15534 ns. No new allocations.

## 5.2g.3b (latest validated engine)
Raw reports and normalized CSVs in history for both variants (62 full, 20 index-only). Full AreaMultiHit 879 ns, SimulationRun 381.6 ns, LegalActions 142.9 ns at 2000 entities; trajectories 4.917/14.648 us vs index-only 4.764/14.085 us. Full provisionally selected; revisit with actual search. 6.1a adds two search cases (validated below).

## 6.1a (validated)
Raw report and setup statistics in history/6.1a; normalized CSV in history/BenchmarkResults-6.1a.csv. Depth 2/4: 10.06/54.02 us, 17/93 actions, 592/581 ns per action, 5.28/10.33 KB allocated. CSV byte values approximate conversions of rounded BDN KB (1024 bytes). OS build 26300.9974 differs from previous engine runs. Small deterministic workload, not general search throughput. 6.1b adds two rollout cases (validated below).

## 6.1b
Raw HTML and setup statistics in history/6.1b; normalized CSV in history/BenchmarkResults-6.1b.csv. Per rollout: 10.27/11.25 us, 0 B measured, 5009/5033 actions across 256 samples each (525/572 ns per action). Wins 256/0, no incomplete samples. Three-enemy solvability subsequently demonstrated by MCTS.

## 6.1c validated
Raw HTML and normalized setup statistics in history/6.1c; CSV in history/BenchmarkResults-6.1c.csv (allocated KB as reported, not exact bytes). 600 iterations: 6.358/7.175 ms; 10000: 105.049/117.244 ms. All completed. Three-enemy search samples include 2/600 and 6/10000 wins, not actual policy win rates. Gen2 collections at 10000; backing array hypothesis unprofiled.


## 6.2c.2 policy comparison (validated)
User-reported 224 D combats; raw data and summary in history/6.2c.2. These are policy elapsed times, not BenchmarkDotNet measurements. Weighted per-decision search time: WorldMean 15x400 57.35 ms vs ISMCTS Visits 6k 212.86 ms; WorldMean 5x6000 289.82 ms vs ISMCTS Visits 30k 1168.39 ms. Actual policy outcomes in archive. No new BDN measurements.

6.2c.3: 14 new BDN cases (validated): InformationPrimitiveBenchmarks Observe/Sample/Key (opening and pending, six cases), InformationSearchBenchmarks Information/WorldMean (opening and pending, 6k/30k, eight cases). MemoryDiagnoser, includes returned allocations; full-search measurements exclude observation capture, use seed 123, no telemetry. Raw reports and setup lines now in history/6.2c.3; normalized rows in BenchmarkHistory.csv and history/BenchmarkResults-6.2c.3.csv (rounded BDN units converted to approximate bytes; KB=1024, MB=1024^2).


Key primitive 5716.9/5776.4 ns (opening/pending), Sample 796.2/815.4 ns. Opening 30k ISMCTS 1387.82 ms and 711.19 MB vs WorldMean 368.56 ms and 6.31 MB; similar action counts 582792/581169. Key time ~60% of aggregate instrumented 30k search; BDN allocation is cumulative, not peak. See archive for complete comparisons, projection and visit diagnostics.

6.2c.4 validated: added KeyCompactProbe and KeyCompactStore (four primitive cases), InformationString (four full-search cases), Information now measures compact as default. 22 Information* BDN cases, 92 total. Reference serializer unchanged; generic reference traversal in same build is the primary A/B baseline (historical comparison secondary). User reported all 22 cases, with raw HTML and normalized measurements in history/6.2c.4 and history/BenchmarkResults-6.2c.4.csv (MB rounded conversions approximate).


6.2c.4 results: CompactProbe 504.4/556.5 ns, 0 B; CompactStore 543.4/598.9 ns, 656/744 B. Full opening 30k compact 691.83 ms, 154.11 MB vs string 1416.99 ms, 711.19 MB vs WorldMean 364.30 ms, 6.31 MB. User reports 262/262 tests; exact historical and paired result/work fields match. Key now ~7.3% of instrumented compact 30k time; old fresh sampling estimated from primitive measurements as 65.2/71.9 MiB per 30k samples, not isolated full-search GC attribution.

6.2c.5 validated: six new BDN cases: SampleReuse (two warmed fixtures), InformationClone (compact + fresh sampling, four full-search cases). Information now compact + reusable, InformationString explicitly string + fresh, WorldMean unchanged. Same-build full comparison and prior key comparison archived; 28 Information* cases, 98 total.

6.2c.5 validation: 276/276 tests. Raw BDN/CSV history/6.2c.5, 28 normalized rows history/BenchmarkResults-6.2c.5.csv. Warm sample 812.4/803.3 ns, 2280/2512 B; reuse 418.5/410.0 ns, 0 B. Full 30k opening reuse 619.85ms/61.88MiB vs fresh 750.15ms/154.11MiB; pending reuse 578.18ms/54.87MiB vs fresh 680.79ms/142.24MiB. 15.1–20.6% time, 59.5–62.7% cumulative allocation saved. All 21 shared deterministic CSV fields match prior phase; timing variance precludes precise causal attribution.

6.3a.1/6.3a.2 adds ExactStateKeyBenchmarks Probe/Store on two fixtures (four cases, 102 total, pending). No comparisons of algorithm speed alone until diagnostics show meaningful duplicate states. Instrumented search time includes tracking and is not BDN; payload integer totals are not actual retained memory.

6.3a.2 validated: 317/317, four new BDN cases, raw measurements and 25 diagnostic pairs in history/6.3a.2, normalized history/BenchmarkResults-6.3a.2.csv. Exact probe 587.5/624.7 ns, 0 B; store 645.2/692.8 ns, 856/944 B. Diagnostics show D depth8 24.1% pre-cutoff ongoing same-depth repeats and D 30k MCTS 29.2% duplicate actual reached histories. Not measured subtree savings.

6.3a.3 adds DfsTranspositionBenchmarks (TargetSwap4/8, DOpening4/6, Plain/Transpositions, eight cases, 110 overall). Full table call incl setup, key allocations and stats. Compare same bounded results and actual action reduction; if both action-limited, distinguish runtime at cap from search progress. Console 15 pairs, fixed action budget and path replay; timings pending.

6.3a.3 validated: 340/340 tests, 15 paired console rows and eight BDN cases in history/6.3a.3, normalized history/BenchmarkResults-6.3a.3.csv (rounded KiB converted to approximate bytes). D depth6 simulated actions 252448 -> 194327 (-23.02%), DOpening6 46.071 -> 44.977ms but 27.71 -> 8787.74KiB; TargetSwap8 1.910 -> 0.556ms, 23.15 -> 173.42KiB. TargetSwap4 and DOpening4 slower. D depth8 both modes capped, no incumbent difference. Table remains optional.

6.3a.4 candidate: MctsTranspositionBenchmarks Tree/Graph, TargetSwap/DOpening/DPending at 6k/30k iterations, 12 new cases (122 total). Complete per-call search incl best trace, table work and returned statistics. Separate paired console quality/oracle, fixed iteration/time, and real full-combat policy results. No measurement yet; graph hits and payload counts are not saved actions or retained memory, node-count semantics differ. No rerun of previous benchmark suites needed.

6.3a.4 validated: 356/356, all 12 new BDN rows and raw quality/search/policy in history/6.3a.4, normalized history/BenchmarkResults-6.3a.4.csv. DOpening 30k tree/graph 358.37/407.14ms, 5132.97/37845.37KiB; DPending 360.20/401.65ms, 5133.17/37700.84KiB. All six pairs slower with graph. D 100ms actual policy 5/8 vs 7/8 wins (small sample), time/decision ~equal, graph iterations/decision ~15% fewer. Table optional, no default enablement.

6.3b.1 candidate: RolloutStrategyBenchmarks Uniform/Weighted/Mixed, A/DOpening/DPending (9 cases, per rollout, independent seeds within batch256, warm workspaces); MctsRolloutStrategyBenchmarks same three strategies, DOpening/DPending 6k/30k (12 cases, full ordinary tree incl best trace). 21 added, 143 overall. Full BDN and console results pending. Actual trajectory actions vary by mode; compare ns/rollout and work-adjusted performance with counts from setup/CSV, not isolated action selector cost. Full paired policy fixed time and iterations determines practical quality. No unrelated reruns.

6.3b.1 validated: 21 BDN results and CSVs in history/6.3b.1; normalized history/BenchmarkResults-6.3b.1.csv and setup CSVs. A direct Uniform/Weighted/Mixed 9.875/8.784/9.725us, DOpening 11.319/13.264/12.478us, DPending 11.419/12.896/12.015us, no measured allocation. DOpening MCTS30k 363.77/402.81/388.54ms, DPending 366.19/404.60/369.64ms, ~5.01/5.02/5.01MiB. Weighted action counts increased ~15–17%; no material per-action overhead shown (composition differs). D policy 600 Weighted14/16 vs Uniform0/16 and 25ms16/16 vs2/16. 385/385 tests, historical Uniform deterministic overlap exact.

6.3b.2 candidate: RolloutWeightBenchmarks A/DOpening/DPending x weights1/2/4/8/16 (15 cases, warm batch256 per rollout) and MctsRolloutWeightBenchmarks DOpening/DPending x 5 weights (10 full 6000-iteration ordinary tree cases, capture best). 25 new, 168 overall. Setup work counts and equality checks for reference weights. No unrelated reruns; compare same-build cost and effort, not just wall-clock. Console 400 direct summaries, 640 oracle, 400 fixed/time single-search, 960 C/D lower-budget policy attempts plus optional higher-budget extension. Results pending.


6.3b.2 validated: 421/421, 25 BDN rows normalized history/BenchmarkResults-6.3b.2.csv; all seven user files and setup counts in history/6.3b.2. MCTS6k DOpening w1/4/16 73.14/80.50/84.69ms, DPending72.70/81.74/83.57ms; within same run rounded allocations unchanged1.26/2.51MiB respectively. Warm direct0B. D600 w16 32/32 vs Uniform0/32, w4 28/32; 6k nearly saturated, no weight default. Historical deterministic common rows match.
 
6.3b.3 candidate: RestrictedRolloutBenchmarks pending false/true x600/6000 total iterations x1/4/8/16 x WorldMean/InformationVisits (32 new,200 total); setup counts, PIMC6x100/15x400, one shared ISMCTS tree. Compare complete search call incl sampling/key overhead, actual rollout work, allocation; benchmark prebuilt observations as before, console records per-decision observation cost. Actual quality same total iterations/cooperative time. No unrelated reruns needed.

6.3b.3 validated: 32 rows normalized history/BenchmarkResults-6.3b.3.csv, raw reports and setup counts history/6.3b.3. SDK10.0.405. DOpening6k w16 PIMC85.160ms/1385.25KiB, ISMCTS118.600ms/12709.73KiB; DPending83.426ms/1105.87KiB and109.896ms/10007.17KiB. ISMCTS6k 1.28–1.47x time and ~9.05–9.44x allocation at equal iterations. No material weight allocation growth; longer rollout work and composition change. 451/451 user validated.

7.5 candidate: optional Core metric sink (null default), four new CombatMetricBenchmarks comparing null vs lightweight counting sink on Strike/EndTurn. Compare unchanged Simulation, GeneralEffect, Replay, Rollout and Mcts benchmarks against validated 7.4 on identical hardware/power conditions; existing benchmark code unchanged. No measurements yet, no asserted throughput improvement or regression. Workbench stats aggregation not part of this dispatch-only benchmark. See CombatStatistics.md for commands.
