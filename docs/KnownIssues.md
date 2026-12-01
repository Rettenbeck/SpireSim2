# Known issues and open assumptions
## P0 — 5.2g.2b validation pending
- 5.2g.1-fix1 validated by user: 174/174 and 20 benchmark cases. 5.2g.2a validated 187/187; 5.2g.2b requires local test/benchmark validation.
- Unmovable assumptions: zero gain does not consume; mid-turn additional stacks increase quota; replay is a separate execution. Evil Eye split applies Dexterity to each gain (not independently game-confirmed). Rage excluded explicitly. Nested execution and clone audit pending.
- NextFreeAttack on free autoplay remains unconfirmed; current consumption retained. X and star payment rules confirmed. Additional cost/replay interactions require validation.
- Character pools use player DefinitionId; 0 Ironclad, unregistered character returns empty (no generation). Regent pool not available. Workbook name sets audited, no live-game validation.
- Flame Barrier shares Thorns handler; generic damage-event vs attack distinction remains a later audit (e.g. Juggernaut). Colossus expiry ordering still subject to TurnStart audit.

## P1 — 5.2g.2 correctness audit
- Terminal cleanup drops pending reactions/played events; Feed only special synchronous fatal, minion exclusions unknown.
- TurnStart subscriber snapshot before draw may miss newly added powers. Selection continuation ordering corrected in 5.2g.2b; pending validation. Audit nested events and Cascade finalizers, replay dead-target non-target effects, PenNib/Juggling timing.
- Dynamic damage/block absolute overrides inconsistent; targetless preview uses hardcoded specialized IDs. Pillage pre-draw inspection may diverge under nested autoplay.
- ExhaustBatch/Stoke snapshot IDs; reactions moving/deleting queued cards need tests. Direct creation in combat requires RegisterEntity. Status/Curse playability type-level only.
- Enemy AI fixed attack; enemy/pet powers, Artifact, generic debuffs, full relic/potion coverage, atomic multiselect/random offers not implemented. Hologram and non-Ironclad prototype cards not live verified. Havoc empty draw, Brand no selectable card, exact rounding and temporary strength timing open.
- Search hidden information, known order preservation, sampling and strategy fusion unresolved; search project empty.

## P2 — performance
Regular simulation 323.6 ns (5.2e.1) to 401.4 ns (5.2f.2); cause not profiled. Broad latest slowdown may include measurement environment. Compare same machine/build and profile before optimizing. All measured non-Clone paths 0 B after warmup, not guarantee for buffer growth or arbitrary states.

5.2g.2a validator checks public logical state, not private buffer capacities or completeness of event registration against definitions. Pending reaction snapshots may legally reference deleted listeners; do not require all effect IDs to be alive. Terminal structural cleanup tests do not certify terminal reaction semantics. Seeded decks are bounded samples, not exhaustive card coverage.
