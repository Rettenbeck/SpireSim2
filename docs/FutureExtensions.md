# Future extensions and design boundaries
Agreed sequencing now lives in Roadmap.md; these are possible designs, not additional immediate implementation commitments.
- Versioned lossless running-combat snapshots implemented and user-validated in 7.2b, including RNG, effects, pending decisions, IDs and round-trip continuation tests. Future version migration as needed. Separate readable debug view, game adapter observation and ML export from internal layout. Rebuild derived indices only if semantics preserved.
- Game mod adapter: observable state import, background anytime recommendations, cancellation on state change. No hidden information leakage. Card reward comparisons using matched future encounter samples; report risk and actual potion consumption. Potion subset restrictions/Pareto analysis optional.
- ML: export definition identity, instance references, entity features/relationships, legal action masks, search statistics and version metadata. Raw IDs are not semantic features. Policy/value models or expert iteration later.
- Run simulator separate from CombatState: map, encounters, shops, events, rest sites, rewards, persistent deck/resources. Transfer combat results back to RunState; do not copy macro state at each combat node.
- Multiple search algorithms and evaluators; avoid speculative interfaces beyond immediate requirements. No implementation commitment.

Search optimization candidates: cache terminal rewards, compare selective nonterminal checkpoints vs full states vs root replay; measure terminal visits, nodes and replay actions per iteration at 30k/100k/300k (raise global action budget explicitly). Reuse node storage; profile GC. User prototype ~1s/600 and ~3s/100k, saturation hypothesis unverified; not a controlled speed comparison.


## 6.2b
Mod adapter may need event-driven knowledge tracking for explicitly placed draw cards; do not infer knowledge from hidden state. Deferred.


## 6.2b.2
6.2b.2: expand pending continuation audit and knowledge tracking before general mod integration. Compare equal time budgets after initial equal-iteration study.


## Post-search milestone ideas (user, 6.3b.2)
Nested MCTS as deliberately expensive rollout-quality reference on richer realistic states: compare pure Weighted16 and future cheap heuristics to nested MCTS with controlled inner budgets and repeated fresh inner searches (or exact DFS oracle on provable small worlds). Separate standalone rollout strength, outer search quality at equal outer iterations and equal total work/time; stronger continuation may hide bad initial choices or reduce useful contrast. MCTS not guaranteed optimal. Perfect-information continuation only privileged diagnostic, not achievable fair-policy bound; restricted nested policy must observe only revealed state and avoid hidden RNG/order. No implementation now; revisit after content/roadmap review. Milestone review completed; this remains deferred to richer content.


## Post-search retrospective and user priorities
- Original text/list-based WPF Combat Workbench; interactive scenarios, manual play, diagnostics, optional console commands, controlled mutation, undo/redo, save/load and solver modes.
- Foundational statistics immediately after client, before enemy expansion. Descriptive only: actual draw counts separated from hand returns/generation, play vs automatic/repeated execution, damage before block/after block/actual HP loss and overkill, block absorption and expiry (not inherently waste), resource gains/spends/expiry and deck cycles. Separate direct vs indirect attribution; never equate play frequency or resource utilization with causal card quality. Optional trace/reducer outside copied state; check overhead and deterministic equivalence when disabled.
- Paired card/position perturbation studies across sampled decks/encounters, with fair player observation on each run; measure risk, outcome distribution and conditional performance, not merely averages. Retain provenance, seed, and game/content version.
- User has extensive actual run data; create fixture library with authentic deck/encounter combinations, validate data fields/version and distinguish approximations from exact replay. Keep synthetic targeted fixtures and separate train/validation/test data by entire run.
- Replay against game action/outcome traces when the later adapter permits; explicitly align resolved random outcomes and input knowledge before comparing. Stable definition IDs and versioned DTOs, not raw numerical instance IDs as ML features.
- Policy/value learning: restricted search as teacher, legal-action masks, variable entity/candidate sets, no hidden labels/features from one privileged world. Imitation first, possible expert iteration; learned rollout/value only after quality and speed measured.
- First practical milestone: Act 1 Ironclad combat solver, not autonomous macro runs. Regent interleaving approved in principle; user enjoys playing him. Version-pinned combat coverage and explicit unsupported effects before integration.
