# Roadmap
Completed through 5.2g.3b: state, simulation, decisions, events, Ironclad, handoff, correctness audits and targeted optimization. See Changelog for history. Both 3b variants validated by user (205 tests each).

- 6.0: search concept agreed.
- 6.1a: deterministic reference DFS, terminal evaluator, limits, tests and benchmarks (validated: 211/211).
- 6.1b: uniform random rollouts, separate search RNG, safety limits and benchmarks (validated: 216/216).
- 6.1c: deterministic UCT MCTS, robust child, reusable working state, compare with DFS (validated: 222/222).
- 6.1d: full combat policy evaluation, fixed world seed, four scenarios, five budgets (validated: 224/224).
- 6.1e: deterministic diagnostics, best path capture and replay, random ties and retained incumbent comparison (validated: 226/226).
- 6.2a: observation model, sampling unknown information and leakage tests (validated: 231/231; normal decisions only; pending decisions remain open).
- 6.2b.1: PIMC root aggregation (validated: 234/234; known strategy-fusion limitation).
- 6.2b.2: restricted pending selections and full policy comparison (validated: 237/237).
- 6.2c.1: observation-branching root-sampled MCTS (validated: 243/243).
- 6.2c.2: full policy comparison on fresh worlds, 6k/30k budgets and selected PIMC baselines (validated: 246/246; D measurements archived).
- 6.2c.3: opt-in ISMCTS cost, tree and observation fragmentation diagnostics; isolated allocation benchmarks (validated: 251/251; diagnostics and 14 BDN cases archived).
- 6.2c.4: exact compact observation key with reusable lookup scratch and collision-checked owned payloads, original string path as reference (validated: 262/262; paired measurements archived).
- 6.2c.5: reusable ISMCTS world sampling, same determinization and RNG, fresh-clone reference retained (validated: 276/276; paired measurements archived).
- 6.3a.1/6.3a.2: privileged exact-world identity and opt-in deterministic DFS/MCTS diagnostics (validated: 317/317; exact duplication measurements archived).
- 6.3a.3: optional deterministic DFS completed bounded-subtree table (validated: 340/340). Same exact state + remaining depth, no incomplete entries, preserve reference. Real savings workload-dependent, keep opt-in.
- 6.3a.4: deterministic MCTS exact state/depth graph, separate edge visits/value from shared state arrivals and outgoing policy (validated: 356/356). D 100ms policy promising but small sample and cost higher; opt-in graph retained. Further transposition/normalization evaluation deferred to larger realistic content.
- 6.3b.1: optional Uniform/Weighted/Mixed rollout strategies on ordinary deterministic MCTS, isolated EndTurn weight experiment (validated: 385/385). Weighted4 strongly improves D actual policy and modestly improves C HP; both alternatives retained, no default or information-search changes.
- 6.3b.2: configurable voluntary EndTurn weight (1/2/4/8/16) sensitivity, known vs fresh seeds, first-search winning signals, low budgets and optional extended policy (validated: 421/421; full and extended results archived). Weight16 preferred candidate; keep default Uniform.
- 6.3b.3: opt-in 1/4/8/16 restricted rollout weights, equal-iteration world-split sweep and cooperative overall-time comparison, actual restricted C/D policy (validated: 451/451, 1536 actual combat attempts, 43 missing recommendations explicitly identified; all fixed budgets complete). Preserve Uniform and coverage checks.
- After 6.3b.3 validation: explicit search milestone retrospective, discuss future ideas and decide next content/roadmap with user; no automatic switch of defaults or implementation of Regent until agreed. Nested MCTS rollout reference deferred until more realistic content.
- 5.3: Regent after first search milestone; obtain current reference data first. Larger realistic search scenarios (enemy AI, bigger decks, relics) deferred until sufficient game functionality; keep current small reference scenarios for controlled comparisons.
- Long-term possibilities: FutureExtensions.md. No commitment to implement speculative features.
