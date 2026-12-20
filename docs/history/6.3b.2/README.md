# 6.3b.2 validation — rollout weight sensitivity
User confirmed 421/421 tests. All seven supplied files preserved byte-for-byte, plus normalized console setup rows (decimal commas converted to dots) and 25 BDN cases in ../BenchmarkResults-6.3b.2.csv. Windows 11 build 26300.10251, SDK 10.0.204, runtime 8.0.34 X64 RyuJIT AVX2, BDN 0.14.0; processor unspecified. Rounded allocations approximate binary bytes, not peak memory.

Full checks: 400 direct rows, 409600 completed; 640 exact oracle searches all at requested budget; 400 single searches (240 fixed, 160 timed; 86 incomplete timed trajectories); 960 main +640 extended actually played fights, 1355 victories, 245 defeats, none missing or capped. Fixed policy work = requested iterations x searches, timed 9609 incomplete trajectories only. All overlapping weight1/4 results vs 6.3b.1 exact on shared deterministic fields: 80 direct rows, 256 oracle, 32 fixed search, 128 fixed-policy rows. Setup work for weights1/4 likewise agrees with prior BDN setups. No time-based equality expected.

## Standalone rollouts
16384 samples per scenario/weight (16 world seeds x1024 independent rollout seeds).
| Scenario | w1 | w2 | w4 | w8 | w16 |
|---|---:|---:|---:|---:|---:|
| A | 16379 | 16376 | 16379 | 16378 | 16378 |
| B | 12159 | 15497 | 16228 | 16312 | 16346 |
| C | 1236 | 3577 | 5829 | 7355 | 8286 |
| D | 13 | 42 | 151 | 203 | 268 |
| DPending | 4 | 16 | 48 | 62 | 82 |

D w16 1.636% vs Uniform 0.0793%, C w16 50.57% vs 7.54%. A mean HP 63.09->73.40. Improvement on both seed groups, not proof of generalization to new content. Exact oracle all weights optimum at 100+ iterations, Small at 10 Uniform 15/16 vs weighted 16/16, ProvenWin at 10 all 0/16 as before.

## Actual fixed-world tree policy
32 fights per scenario/weight/budget (16 world seeds x2 search seeds).
| D budget | w1 wins | w2 | w4 | w8 | w16 |
|---|---:|---:|---:|---:|---:|
| 100 iterations | 0 | 0 | 3 | 5 | 5 |
| 600 iterations | 0 | 14 | 28 | 26 | 32 |
| 6000 iterations | 25 | 32 | 32 | 32 | 32 |
| 25ms | 12 | 28 | 31 | 32 | 32 |
| 100ms | 27 | 32 | 32 | 32 | 32 |

D w16 at 600 32/32 (16/16 Known50–57 and 16/16 Fresh58–65), 27.65625 mean HP; at 6000 28.625 HP vs w8 28.875, at 100ms 28.71875 vs w8 28.6875. w16 converts four w4 defeats at 600 with no reverse; across all five budgets vs w4, 9 defeats converted, 2 reverse, net +7 wins. At 100 iterations weak for all; w8 same five victories as w16, four conversions and four reverses. C all win except one Uniform100 loss; mean HP higher overall, w8 better than w16 at 100 &25ms; w16 marginally best at600/6000/100ms. Saturation at high budgets. Outcomes correlated across budgets/seeds; no inference of universally optimal weights.

Sparse-reward diagnosis D: first search at 600 iterations with any winning sample 7/32,26/32,30/32,31/32,32/32 for 1/2/4/8/16. Across each complete fight, no-win searches at 600: 161/169,90/561,20/997,27/989,0/1136. Later states vary; initial root isolates equal observations/fixed worlds. At 100 iterations, 1/4/14/19/21 opening searches with win. DOpening single-search 600 average root actions with win signal 0.25/0.875/2.875/4.125/4.375. Both DOpening and DPending 6000 combined: 29/153/300/475/594 sample wins of 96000 each. A sampled winning continuation is not proof of optimal recommendation. Full policy timing across all fights ~26.45 minutes of summed recorded elapsed time; more successful fights may require more actual decisions.

BDN warmed standalone all zero measured allocation. A w1/4/16 9.898/8.776/8.533 us; DOpening 11.339/13.576/14.192 us; DPending 11.703/13.174/13.927 us. MCTS6k DOpening 73.14/80.50/84.69 ms, DPending 72.70/81.74/83.57 ms for 1/4/16; w16 vs4 +5.2% and +2.2% time, +5.7% and +4.6% simulated actions; rounded allocations same across weights (1.26 and2.51 MiB respectively). Different action mix; no isolated selector latency claim.

Decision: w16 most promising, w8 close and sometimes better, no default change; do not extend to more extreme values on simplified fixtures now. Transfer 1/4/8/16 to restricted PIMC and ISMCTS before milestone review. User proposes nested MCTS as expensive rollout reference for later realistic content (not guaranteed optimal; privileged vs restricted, equal work vs equal outer iterations), agrees to 6.3b.3 first and then an explicit broader roadmap review.
