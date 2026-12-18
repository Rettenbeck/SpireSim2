# 6.3a.1 / 6.3a.2 — validated exact state diagnostics
User reported 317/317 tests, all 25 comparison rows, 193 per-depth rows and four BDN cases. No diagnostic truncation. Per-depth counts reconcile with summaries; all completed program checks compare diagnostic vs unchanged plain result and work. BDN environment: Windows 11 10.0.26300.10251, SDK 10.0.204, .NET 8.0.34 X64 RyuJIT AVX2, BDN 0.14.0, processor not reported.

| Context | Exact probe ns/B | Exact store ns/B |
|---|---:|---:|
| Opening | 587.5/0 | 645.2/856 |
| Pending | 624.7/0 | 692.8/944 |

DFS TargetSwap depth 4: 42/167 duplicates; depth 8: 2642/3095 (85.4%), only 453 unique, 1324 pre-cutoff ongoing same-depth repeats. D depth 8 (all four capped at 50k actual actions): 69016/200004 duplicates (34.5%), 8480 pre-cutoff ongoing same-depth repeats / 35161 such ongoing nodes (24.1%), 58658 repeats at cutoff, 1878 terminal repeats incl the 87 cross-depth new pairs. Cutoffs and terminal repeats are not saved subtrees. Cross-depth repeats do not establish cycles.

| MCTS budget | TargetSwap reached/duplicates | Four D roots reached/duplicates |
|---|---:|---:|
| 600 | 302/129 (42.7%) | 2404/323 (13.4%) |
| 6000 | 2011/1577 (78.4%) | 24004/4815 (20.1%) |
| 30000 | 3372/2732 (81.0%) | 120004/35027 (29.2%) |

D MCTS 30k duplicates 26.6–34.7% across roots, all ongoing same-depth. No MCTS cross-depth new pairs in these runs; no proof of absence of cycles. TargetSwap has terminal repeats. D 30k retained frozen key payload 15.6–17.5 MiB per root (not total managed table memory). Timing variable; 30k D aggregate plain 1521.93 ms vs diagnostics 1684.71 ms, tracking 145.05 ms, includes instrumentation. This is measured exact duplication, not an estimate of resulting speedup or policy-quality changes. User approved deterministic DFS table first; no MCTS merging or semantic normalization yet.
