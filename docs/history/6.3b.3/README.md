# 6.3b.3 validation — weighted restricted searches (2026-12-20)
User confirmed 451/451 tests, all four supplied raw files archived byte-for-byte, 32 setup lines normalized and 32 BDN cases in ../BenchmarkResults-6.3b.3.csv. SDK10.0.405 (prior 10.0.204), .NET8.0.34 X64 RyuJIT AVX2, BDN0.14.0; CPU unspecified. Rounded allocations converted approximately to binary bytes. All historical source files untouched.

1088 single searches: all requested configurations present with unique keys; 704 fixed completed exactly budget, 384 timed (911 incomplete trajectories), 13 missing recommendations all PIMC/time. 1536 actual fight attempts (1152 main+384 extended): 1435 victory,58 defeat,43 MissingRecommendation, no ActionLimit. Fixed completed exactly budget x searches; 68854 incomplete timed trajectories, no fake fitness. All missing fitness rows correspond to missing recommendations. Timed runs directional. Total recorded elapsed ~2.40min single searches and36.72min actual attempts (not independently timed execution).
24 fixed Uniform D overlaps with 6.2c.2 (8 each WorldMean15x400,60x100,InformationVisits6000) agree exactly on all 15 shared deterministic fields: outcome, fitness, HP, actions, turns, searches, pending searches, sampled/complete worlds, completed iterations, simulated actions, missing coverage, budget stops, information nodes and iterations/tree. Historical BDN setup actions for weight1/6000 match prior phase for both contexts & methods. No claims of independent test execution by author.

## Full D policy
16 attempts per configuration (8 worlds x2 seeds). All 600/6000 fixed cases terminal. Columns are wins (not win rate among completed).
| Budget | Mode | w1 | w4 | w8 | w16 |
|---|---|---:|---:|---:|---:|
| 600 | PIMC6x100 | 5 | 16 | 16 | 15 |
| 600 | PIMC15x40 | 5 | 15 | 16 | 15 |
| 600 | ISMCTS | 3 | 16 | 15 | 16 |
| 6000 | PIMC15x400 | 15 | 16 | 16 | 16 |
| 6000 | PIMC60x100 | 13 | 16 | 16 | 16 |
| 6000 | ISMCTS | 15 | 16 | 16 | 16 |
| 25ms | PIMC5 | 13 | 16 | 16 | 16 |
| 25ms | PIMC15 | 13 | 13 | 11 | 12 |
| 25ms | ISMCTS | 9 | 16 | 16 | 16 |
| 100ms | PIMC5 | 16 | 16 | 16 | 16 |
| 100ms | PIMC15 | 16 | 15 | 15 | 14 |
| 100ms | ISMCTS | 14 | 16 | 16 | 16 |

D600: weight1->4 (and1->8) changes 34 losses to wins, zero reverse across48 pairs; w16 changes34 with1 reverse. w16 ISMCTS 16/16, mean24HP vs Uniform3/16&2.375HP (incl defeat); w8 PIMC6x100 16/16 mean23.9375HP; 15x40 w8 16/16 mean21.625HP. All these best configurations win8/8 on each known and fresh group. D6000 all weighted win; best PIMC15x400 w16 mean27.5625HP vs60x10025.875, ISMCTS w4 26.375HP vs w16 25.625. No demonstrated shift toward more worlds despite improved signal. C all fixed and timed5/ISMCTS win, except 15-world timed failures; C600 PIMC6x100 w8 mean40.25HP, ISMCTS w16 39.9375, at6k PIMC15x400 w8 40.625. D25ms w16 PIMC5/ISMCTS16/16 and25.6875/25.875 mean HP; D100ms w16 both16/16 and27.1875/27.3125HP. Correlated small seed sample and simplified enemies; no universal optimum.

## Sparse reward/coverage
D600 first-search any win Uniform PIMC6/15/ISMCTS 5/1/7 of16; all weighted variants16/16. ISMCTS w16 no-win searches0/581 vs Uniform243/376; PIMC6 w8 0/567 vs Uniform223/391. DOpening600 isolated ISMCTS w1->16 mean root actions with win0.5->5.0; PIMC15 0.375->5.625. First search comparisons same root; later actual paths differ. DOpening30k PIMC5/w16 6362 win samples of240000 vs PIMC60 3114 and ISMCTS3528, heavily driven by world51 (two seeds contribute4231/6362), not proof of actual policy strength or lower strategy fusion.

Time-budget PIMC15 failed to recommend at least once in34/128 fights at25ms (26.56%),9/128 at100ms (7.03%); no such failures for PIMC5 or ISMCTS across512 timed fight attempts (both budgets, both modes). All43 policy failures from strict coverage, not defeat. 13/1088 isolated missing rec: 4 stopped before all worlds, 9 all trees launched but insufficient per-world root coverage, every root action visited in aggregate. PIMC5 3/128 timed single-search failures, so observed zero full-fight failures not a reliability guarantee; PIMC15 10/128. Time slices and scheduling/GC overhead, incomplete per-world coverage are limitations; do not conclude weight16 caused failures, no automatic fallback in this phase. Future live mode needs explicit coverage-aware fallback, e.g. completed comparable subset, Visits or a legal safe policy, separately validate tradeoff and do not silently change current WorldMean.

## Performance
Same-build BDN across weights PIMC6000 69.196–85.160ms, ISMCTS95.219–118.600ms. At w16 DOpening 85.160/118.600ms and 1385.25/12709.73KiB; DPending83.426/109.896ms,1105.87/10007.17KiB. ISMCTS1.28–1.47x time at6k, ~9.05–9.44x cumulative allocated bytes; at600 1.14–1.25x time,4.07–5.81x bytes. w16 vs1 6k +18.3/+20.6% PIMC, +12.4/+15.4% ISMCTS; more actions, little change in allocation within algorithm. In setup ISMCTS nodes=iterations+1 all 16 cases (one expansion per iteration in fixtures, not proof of no prefix reuse). No direct peak-memory or isolated selector inference. Timed D25ms w16 mean completed iterations/decision PIMC5~3003,ISMCTS~2229 despite similar elapsed; both high quality. Actual fight times differ with number of decisions.

Conclusion: strong validated improvement, especially near 600 iterations. Practical provisional presets to discuss: PIMC6x100 w8 (low fixed budget),15x400 w16 (higher),5 worlds w16 (timed, still coverage failure possible), ISMCTS w16 strong alternative especially low iterations; preserve all default APIs Uniform pending explicit decision. No evidence that more PIMC worlds generally better. User requested project milestone retrospective and future content/architecture planning now. No automatic implementation of further phases or default change.
