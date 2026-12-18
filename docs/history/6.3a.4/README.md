# 6.3a.4 validation — deterministic MCTS transposition graph

User verified 356/356 tests; raw console CSVs (256 quality rows, 120 single-search rows, 64 policy rows) and 12 BDN cases preserved here. Accounting checks on raw search rows pass; no missing recommendations, all policy combats terminal; every fixed-iteration single search completed its requested budget. Maximum graph table entries 34,307; no capacity misses in single-search experiment. Timed incomplete samples expected (no fabricated reward).

Exact oracles: Small 15/16 optimal at 10 and 16/16 at 100+ iterations for both; ProvenWin 0/16 at 10 (both find optimal terminal witnesses but recommend EndTurn under robust-child visit ties), 16/16 at 100+. All 128 paired regret values identical, not all recommendations identical.

Eight matched D opening/pending single searches per budget (mean best terminal witness, not actual combat policy):
| Budget | Tree best | Graph best | Graph hits / first edge lookups |
|---|---:|---:|---:|
| 600 | -0.5984375 | -0.7390625 | 6.58% |
| 6000 | -0.0359375 | -0.2046875 | 7.95% |
| 30000 | 0.1234375 | 0.115625 | 9.29% |
| 25ms | -0.1765625 | -0.7390625 | 6.80% |
| 100ms | -0.0359375 | -0.2046875 | 7.98% |
| 500ms | 0.140625 | 0.1203125 | 9.26% |

At 30k D: average 583192.5 / 583787.625 simulated actions, 389.36 / 442.04ms in console, 72 / 80 winning samples across 240k each. Graph 3072.5/33072.5 first-edge key hits average and 30001 reached nodes, key payload ~23.88MiB average. Graph hits not saved visits/actions, and reached state nodes not comparable to reference allocated child slots; 29.2% previous duplicate-history fraction is a different denominator and traversal. Graph rollout actions 82.04% / 73.60% / 68.25% of actual D actions at 600 / 6000 / 30000. TargetSwap 30k hits ~31%; graph 49,733 vs tree 34,421 wins across 60k trajectories, both best witnesses 0.25, more actions on longer successful trajectories; not policy outcomes.

BDN same build (time ms, cumulative allocated KiB; not peak memory):
| Scenario | Iterations | Tree ms | Graph ms | Tree KiB | Graph KiB |
|---|---:|---:|---:|---:|---:|
| DOpening | 6000 | 69.32 | 78.37 | 1292.66 | 7114.77 |
| DOpening | 30000 | 358.37 | 407.14 | 5132.97 | 37845.37 |
| DPending | 6000 | 71.10 | 80.18 | 2572.44 | 8113.52 |
| DPending | 30000 | 360.20 | 401.65 | 5133.17 | 37700.84 |
| TargetSwap | 6000 | 12.26 | 17.50 | 327.57 | 508.91 |
| TargetSwap | 30000 | 123.67 | 155.48 | 327.63 | 594.45 |

Actual privileged D policy (8 paired fights per budget, four world seeds x two search seeds; no incumbent execution):
| Budget | Tree wins | Graph wins | Tree mean fitness | Graph mean fitness |
|---|---:|---:|---:|---:|
| 600 | 0 | 0 | -1 | -1 |
| 6000 | 6 | 6 | -0.0515625 | -0.03125 |
| 25ms | 1 | 1 | -0.834375 | -0.840625 |
| 100ms | 5 | 7 | -0.1828125 | 0.1296875 |

100ms average completed iterations/search 15163.07 / 12912.91; weighted time/search 99.14 / 99.04ms. Two Tree defeats became Graph victories; no opposite outcome, among five joint wins average HP 24.6 / 23.2. Small correlated sample, promising not conclusive; equal per-decision time, not equal per-fight wall time. All six BDN pairs slower with graph; D overhead 11–14%, 30k allocations ~7.4x. Keep graph and DFS table opt-in, defer further transposition/normalization evaluation to larger content-rich scenarios and longer measurements (user preference). Proceed with isolated rollout variants.
