# 6.3b.1 validation — Uniform / Weighted / Mixed

User verified 385/385 tests, four complete result CSVs and 21 BDN cases preserved byte-for-byte. Two setup CSVs normalize the user's pasted console lines (decimal commas converted, identical repeated setup blocks deduplicated). BDN allocations cumulative, not peak memory; rounded KB/MB converted to approximate bytes (binary units) in normalized BenchmarkResults-6.3b.1.csv. Same Windows/.NET/BDN versions as 6.3a.4.

128/128 overlapping historical Uniform exact-oracle, 24/24 fixed-iteration D single-search and 16/16 fixed-iteration D full-policy configurations agree on all shared deterministic result/work fields checked (not timing). All 122,880 direct rollouts complete, 384 oracle runs at requested iterations, 72 fixed-iteration and 72 timed single searches; all 384 actual policy fights terminal (328 wins, 56 losses), no missing recommendation. Fixed-iteration policy completed requested iterations for every decision.

## Direct rollout comparison
8,192 samples per scenario/strategy, eight world seeds x 1024 independent rollout seeds. Wins:
| Scenario | Uniform | Weighted4 | Mixed |
|---|---:|---:|---:|
| A | 8190 | 8189 | 8192 |
| B | 6086 | 8113 | 7527 |
| C | 611 | 2856 | 1323 |
| D | 6 | 73 | 13 |
| DPending | 2 | 15 | 3 |

Weighted wins more for every one of eight B/C/D world seeds; D win fraction still only 0.8911% (Uniform 0.0732%). A mean HP 63.04 / 71.44 / 67.78, actions 18.98 / 17.41 / 18.07. Direct BDN time/rollout A 9.875/8.784/9.725 us, DOpening 11.319/13.264/12.478 us, DPending 11.419/12.896/12.015 us, all 9 zero measured allocation. Dividing by setup actions: A 530/498/526, DOpening 591/552/593, DPending 575/552/564 ns/action (aggregate throughput including all costs, not isolated selector latency). MCTS Weighted BDN time +10.5–17.8%, actual actions +14.7–16.9% across 4 fixtures; 30k ~5.01/5.02/5.01 MiB. No meaningful extra cumulative allocation; composition of actions changes.

## Exact oracle and D single-search
Small at 10 iterations optimal 15/16,16/16,16/16; ProvenWin at 10 all 0/16 despite optimal best witness (known tie-break issue). Both fixtures all optimal at 100+ iterations for all modes.

Eight paired D roots/search seeds per budget:
| Budget | Uniform best fitness mean | Weighted4 | Mixed |
|---|---:|---:|---:|
| 600 | -0.5984375 | -0.0796875 | -0.4625 |
| 6000 | -0.0359375 | 0.1625 | -0.0296875 |
| 30000 | 0.1234375 | 0.2078125 | 0.15625 |
| 25ms | -0.1921875 | 0.0953125 | -0.315625 |
| 100ms | -0.0359375 | 0.175 | -0.0234375 |
| 500ms | 0.140625 | 0.2125 | 0.16875 |

Total winning simulation samples at 600 3/16/4, 6000 17/145/47, 30000 72/742/245 (each 240k at 30k); at 100ms 22/165/62. These are sample counts, not actual policy wins. Weighted best witness strictly better than Uniform in all eight 6000 and 100ms pairs.

## Actual fixed-world MCTS policy
16 fights per scenario/strategy/budget (8 world seeds x 2 search seeds). C: all 192 fights win; mean remaining HP across four budgets Uniform 38.1875, Weighted 40.65625, Mixed 41.015625.
D:
| Budget | Uniform wins | Weighted4 wins | Mixed wins | Uniform fitness mean | Weighted4 | Mixed |
|---|---:|---:|---:|---:|---:|---:|
| 600 | 0 | 14 | 3 | -1 | 0.1609375 | -0.7640625 |
| 6000 | 12 | 16 | 15 | -0.034375 | 0.3421875 | 0.23828125 |
| 25ms | 2 | 16 | 12 | -0.8359375 | 0.325 | 0.00390625 |
| 100ms | 14 | 16 | 16 | 0.14375 | 0.3328125 | 0.3203125 |

Weighted4 converts 34 Uniform defeats to wins, no reverse, across 64 pairs (correlated repeated worlds/budgets, not independent samples). 62/64 vs 28/64 wins; fitness improves 50, ties 8, worsens 6. Weighted600 14/16 wins at 6.32ms/search vs Uniform6000 12/16 at 56.96ms/search; Weighted25ms 16/16, 26.0 HP mean, 742ms mean total search time vs Uniform100ms 14/16, 21.5 HP, 2334ms. Same per-decision limits do not imply equal full fight time. Privileged simplified scenarios; stronger rollouts need not generalize to all combat mechanics. Mixed slightly better mean HP than Weighted in C full policy despite poorer direct rollouts. User approved isolated five-weight sensitivity experiment; no default or information-search changes yet.
