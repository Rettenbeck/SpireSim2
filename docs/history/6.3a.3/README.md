# 6.3a.3 validation — deterministic DFS transpositions

User reported 340/340 successful tests and supplied the raw console CSV and BDN HTML preserved here. All 15 pairs agree on status, terminal fitness and first witness/path, including the four action-capped depth8 D pairs. Eleven bounds completed, four D depth8 pairs hit 50k actions in each mode; four table runs each abandoned eight active reservations, no capacity misses. A completed bounded search with cutoffs is not generally globally optimal.

Actual simulated actions (aggregate across four matched D roots):
- depth4: 7211 -> 6535 (-9.37%).
- depth6: 252448 -> 194327 (-23.02%); opening seed50 72258 -> 52703, seed51 84489 -> 63331; pending seed50 49822 -> 40818, seed51 45879 -> 37475.
- depth8: 200000 -> 200000 (both modes capped); 5572 hits, no observed improvement in incumbent.
- ProvenWin: 127 -> 91 (-28.35%); TargetSwap4: 166 -> 156 (-6.02%); TargetSwap8: 3094 -> 654 (-78.86%), 202 hits.

Same-build BDN (allocated is cumulative, not peak):
| Scenario | Plain time (us) | Table time (us) | Plain KiB | Table KiB |
|---|---:|---:|---:|---:|
| TargetSwap4 | 92.93 | 115.54 | 11.76 | 45.13 |
| TargetSwap8 | 1909.93 | 555.63 | 23.15 | 173.42 |
| DOpening4 | 1581.94 | 1743.72 | 18.55 | 399.55 |
| DOpening6 | 46070.51 | 44977.20 | 27.71 | 8787.74 |

TargetSwap8 is 3.44x faster, but DOpening6 only ~2.37% faster with 317x cumulative allocation; two shallow cases are slower. Raw BDN report retains runtime/environment and precision. Normalized CSV uses rounded BDN KiB * 1024 (approximate bytes). The table remains optional, not a default speedup. No profile of retained memory or general policy strength. Further DFS micro-optimization deferred; investigate shared state/edge statistics in deterministic MCTS separately.
