# Development contract
Read PROJECT_STATE.md, relevant current docs and actual source before editing. Historical docs are evidence only. If code and confirmed rules disagree, record the discrepancy and fix it with regression tests; never silently reinterpret a confirmed rule. User confirmations outrank inferred mechanics. Ask only when an unresolved rule materially blocks work; otherwise label assumptions.

- Goal: fast deterministic headless combat simulation for branching lookahead and an extensible analysis/solver toolkit. Keep UI, serialization, analytics, adapters, ML and any eventual run-level simulation separate from the Core hot path. The current client is an original technical workbench, not a clone of the game UI.
- Preserve data-oriented typed arrays, stable non-reused EntityIds, immutable shared GameData, value-only persistent effects and decisions. No captured continuations or mutable shared definitions.
- Prefer allocation-free warmed simulation and CopyFrom. Do not retain refs/spans across structural mutation, resize or CopyFrom. Attributes contain owned arrays; deep copy, never alias across states.
- Calculation handlers are pure; reactions schedule persistent effects. Keep event order and RNG consumption deterministic. Search is separate from simulation; do not exploit hidden information.
- Work in small validated phases; preserve tests, add regression cases, measure before optimizing. Do not report unexecuted tests as passed. User runs Windows tests/benchmarks when SDK unavailable to author.
- Update PROJECT_STATE, current rules, issues, coverage, changelog and benchmark CSV when relevant. Distinguish user-reported game rules, reference data, simulator tests and assumptions. Record source/version if known. Avoid duplicated contradictory current instructions.
- Deliver complete solution ZIP per phase unless user requests another workflow. Explain changes, assumptions, blockers and exact validation status. Do not change unrelated code.
