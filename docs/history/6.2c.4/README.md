# 6.2c.4 — validated exact compact key
User reported 262/262 tests and provided both BDN HTML reports (22 cases) and information-key-comparison.csv (12 paired D configurations). HTML filenames normalized in the archive; bytes unchanged. Environment: BDN 0.14.0, Windows 11 10.0.26300.10251, SDK 10.0.204, runtime .NET 8.0.34 X64 RyuJIT AVX2, processor not reported. All 12 configurations reached IterationLimit, 146400 completed iterations per variant, 2866228 action transitions, 450306 key calls, 146400 misses. Paired experiment checks complete result and depth/root-edge statistics. All 17 common outcome/work columns also match 6.2c.3 diagnostics exactly across 12 rows, not a proof over all possible states.

## Primitive BDN
| Context | Observe ns/B | Sample ns/B | String key ns/B | Compact probe ns/B | Compact store ns/B |
|---|---:|---:|---:|---:|---:|
| Opening | 1210.3/3360 | 785.6/2280 | 5751.6/5962 | 504.4/0 | 543.4/656 |
| Pending | 1017.9/3520 | 824.4/2512 | 6035.8/6058 | 556.5/0 | 598.9/744 |

Probe 10.85–11.40x faster, no measured allocation after warmup. Store 10.08–10.58x faster. No guarantee for growth/unseen states.

## Full BDN (allocated MB cumulative, rounded, not peak memory)
| Context | Budget | Compact ms/MB | String ms/MB | PIMC WorldMean ms/MB |
|---|---:|---:|---:|---:|
| Opening | 6000 | 131.82/30.60 | 271.56/134.60 | 72.21/1.35 |
| Opening | 30000 | 691.83/154.11 | 1416.99/711.19 | 364.30/6.31 |
| Pending | 6000 | 124.90/26.29 | 248.76/109.66 | 72.39/1.04 |
| Pending | 30000 | 673.76/142.24 | 1411.82/656.11 | 366.31/10.06 |

1.99–2.10x faster at equal actions/iterations, 76.0–78.3% lower allocation. Against PIMC at equal nominal budgets, compact is 1.73–1.90x slower; not direct policy quality comparison. At 30k summed instrumented stage time across four roots: key 58.99% reference -> 7.28% compact. Console timings variable; do not infer GC cause or exact stage percentages from fixed-order diagnostic time. String and PIMC baselines are consistent with previous run. Further key-only optimization has little upside. All 6.2c.4 modes used fresh sampling: 30k x primitive allocations (2280/2512 B) suggests ~65.2/71.9 MiB sampling allocation, roughly 42%/51% of compact full-search totals, a conditional estimate, not directly profiled attribution. Next targeted phase: reusable sampling (6.2c.5), then defer additional micro-optimizations and investigate search/transpositions.
