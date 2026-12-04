# Future extensions (not scheduled)
- Versioned lossless snapshots including RNG, effects, pending decisions and IDs; round-trip continuation tests. Separate readable debug view, game adapter observation and ML export from internal layout. Rebuild derived indices only if semantics preserved.
- Game mod adapter: observable state import, background anytime recommendations, cancellation on state change. No hidden information leakage. Card reward comparisons using matched future encounter samples; report risk and actual potion consumption. Potion subset restrictions/Pareto analysis optional.
- ML: export definition identity, instance references, entity features/relationships, legal action masks, search statistics and version metadata. Raw IDs are not semantic features. Policy/value models or expert iteration later.
- Run simulator separate from CombatState: map, encounters, shops, events, rest sites, rewards, persistent deck/resources. Transfer combat results back to RunState; do not copy macro state at each combat node.
- Multiple search algorithms and evaluators; avoid speculative interfaces beyond immediate requirements. No implementation commitment.
