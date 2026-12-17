# 6.2c.5 — validated reusable world sampling
User reported 276/276 tests and 28 Information* BDN cases plus 12 paired diagnostic configurations. Raw HTML (filename normalized) and CSV preserved unchanged. Environment: BDN 0.14.0, Windows 11 10.0.26300.10251, SDK 10.0.204, runtime .NET 8.0.34 X64 RyuJIT AVX2, processor not reported. All 21 common result/configuration/work columns match prior 6.2c.4 CSV exactly, including 146400 completed iterations, 0 incomplete, 2866228 action transitions, 450306 key calls, 303906 hits, 146400 misses, 146412 nodes. Comparison executable enforces exact deterministic result/tree equality in both modes.

| Context | Sample ns/B | SampleReuse ns/B |
|---|---:|---:|
| Opening | 812.4/2280 | 418.5/0 |
| Pending | 803.3/2512 | 410.0/0 |

| Context | Budget | Compact fresh ms/MiB | Compact reuse ms/MiB | String fresh ms/MiB | WorldMean ms/MiB |
|---|---:|---:|---:|---:|---:|
| Opening | 6000 | 132.65/30.61 | 105.28/12.40 | 294.81/134.60 | 76.14/1.35 |
| Opening | 30000 | 750.15/154.11 | 619.85/61.88 | 1462.03/711.19 | 372.22/6.31 |
| Pending | 6000 | 120.42/26.29 | 97.03/9.80 | 245.36/109.66 | 71.80/1.04 |
| Pending | 30000 | 680.79/142.24 | 578.18/54.87 | 1389.62/656.11 | 364.60/10.06 |

Same-build BDN: sample 1.94–1.96x faster, no measured allocation warmed. Full search 15.1–20.6% lower elapsed (1.18–1.26x throughput), 59.5–62.7% lower cumulative allocation. Saved 92.23/87.37 MiB at 30k (greater than primitive allocation estimate; reuse of trajectory-expanded capacities is plausible, not profiled). Compared with string/fresh 2.36–2.80x faster, 90.8–91.6% less allocation. WorldMean still 1.35–1.67x faster at equal nominal budgets, no policy-quality inference. 30k instrumented aggregate (four roots) sampling share ~19.32% fresh -> 2.53% reusable; fresh/reuse key 7.50/8.63%, expansion 15.31/26.96%, rollout 42.91/49.26%. Diagnostic timing noisy (e.g. opening 50 at 6k fresh 447.6ms); do not infer regression or precise causal attribution from stage timing. No peak-memory measurement. No further sampling micro-optimization planned before exact-world diagnostics.
