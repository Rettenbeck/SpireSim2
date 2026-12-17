# Phase 6.2c.3 — validated diagnostic measurements
User reported 251/251 tests, supplied all five raw CSVs and BenchmarkSetup.txt. BDN .NET 8, X64, RyuJit; full environment header not supplied. All 12 diagnostic configurations completed at IterationLimit; 146400 iterations, no incomplete samples. Reference keys were strings in this phase.

## Primitive BDN
| Context | Observe ns / KB | Sample ns / KB | Key ns / KB |
|---|---:|---:|---:|
| Opening | 1225.8 / 3.28 | 796.2 / 2.23 | 5716.9 / 5.82 |
| Pending | 1024.1 / 3.44 | 815.4 / 2.45 | 5776.4 / 5.92 |

## Full search BDN (allocated MB are rounded, cumulative, not peak memory)
| Context | Budget | ISMCTS ms / MB | WorldMean ms / MB | ISMCTS actions | WorldMean actions |
|---|---:|---:|---:|---:|---:|
| Opening | 6000 | 273.27 / 134.60 | 73.18 / 1.35 | 116974 | 116487 |
| Opening | 30000 | 1387.82 / 711.19 | 368.56 / 6.31 | 582792 | 581169 |
| Pending | 6000 | 243.20 / 109.66 | 72.27 / 1.04 | 116277 | 115512 |
| Pending | 30000 | 1361.86 / 656.11 | 376.52 / 10.06 | 581231 | 578895 |

Action counts differ by less than 0.7%; therefore the performance gap at these budgets is not explained by the number of simulated actions. ISMCTS approximately 3.3–3.8x slower per action on this workload. At opening/30k roughly 113x cumulatively allocated bytes. Time allocation across instrumented 30k (four configurations weighted by summed instrumented time): Key 60.0%, Rollout 22.5%, TreeAction 4.9%, Sample 4.6%, Expansion 4.0%, Lookup 3.3%, unattributed ~0.7%. Smaller console timings have substantial variability; use BDN and the 30k diagnostic ratios rather than assuming exact percentages or attributing noise to a particular cause.

## Tree and conservative projection
| Budget | Key hits % | Zero-visit nodes % | ID extras / eligible % | Hand extras / eligible % | Total % |
|---:|---:|---:|---:|---:|---:|
| 600 | 53.39 | 77.20 | 9.40 | 10.96 | 20.36 |
| 6000 | 64.05 | 79.92 | 6.58 | 27.41 | 34.00 |
| 30000 | 68.29 | 79.35 | 11.93 | 37.52 | 49.45 |

At opening world 50, 30k, EndTurn sibling outcomes 1757 -> 678 by identity -> 12 additionally ignoring hand order; world 51: 1551 -> 250 -> 8. This does not establish semantic equivalence, optimal policy or fair information preservation; hand order may affect future discard order/shuffling. Max tree depth at 30k was 5–6 atomic actions; leaf expansion naturally produces zero-visit nodes until revisited. Do not equate every zero-visit node to wasted work. Prior decision: tackle representation costs first (6.2c.4), defer normalization and sampling optimization.
