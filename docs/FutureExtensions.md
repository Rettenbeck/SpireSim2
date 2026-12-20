# Future extensions (not scheduled)
- Versioned lossless snapshots including RNG, effects, pending decisions and IDs; round-trip continuation tests. Separate readable debug view, game adapter observation and ML export from internal layout. Rebuild derived indices only if semantics preserved.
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
Nested MCTS as deliberately expensive rollout-quality reference on richer realistic states: compare pure Weighted16 and future cheap heuristics to nested MCTS with controlled inner budgets and repeated fresh inner searches (or exact DFS oracle on provable small worlds). Separate standalone rollout strength, outer search quality at equal outer iterations and equal total work/time; stronger continuation may hide bad initial choices or reduce useful contrast. MCTS not guaranteed optimal. Perfect-information continuation only privileged diagnostic, not achievable fair-policy bound; restricted nested policy must observe only revealed state and avoid hidden RNG/order. No implementation now; revisit after content/roadmap review. User explicitly wants overall milestone closure, additional ideas and agreement on next content after 6.3b.3 validation.
