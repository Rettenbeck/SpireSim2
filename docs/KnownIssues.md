# Known issues and open assumptions
## P0 — 5.2g.1 rule corrections
1. Cruelty: FinalIroncladData.Cruelty multiplies already rounded damage. Add percentage points to Vulnerable stage, test mixed stacks/Weak/rounding.
2. Unmovable: current multiplier (1+Amount) on first card block is wrong. First N eligible direct gains doubled, exclude Rage/potions/passives; Evil Eye currently aggregated, split as appropriate. Pure calculation, consume at actual gain. Clarify one-charge Evil Eye, zero gain and mid-turn power application.
3. Howl: handler queues AutoPlayCard with Value=1, forcing exhaust. Use normal finalization to Discard; test no exhaust event and no repeated end-turn trigger.
4. Flame Barrier: align temporary Thorns semantics and expiry; test blocked attacks and reactive damage non-recursion. Colossus expiry and source filters need regression.
5. X: variable cost already bypasses normal cost calculation, but NextFreeAttack consumed unconditionally on attack. Confirm charge consumption and free autoplay interaction. Test energy/stars and Corruption.
6. Generation: static Ironclad arrays in FinalIroncladData; audit against workbook, introduce player-character pools without copying static data. Regent data not yet available.

## P1 — 5.2g.2 correctness audit
- Terminal cleanup drops pending reactions/played events; Feed only special synchronous fatal, minion exclusions unknown.
- TurnStart subscriber snapshot before draw may miss newly added powers. Selection continuation can be above exhaust reactions. Audit nested events and Cascade finalizers, replay dead-target non-target effects, PenNib/Juggling timing.
- Dynamic damage/block absolute overrides inconsistent; targetless preview uses hardcoded specialized IDs. Pillage pre-draw inspection may diverge under nested autoplay.
- ExhaustBatch/Stoke snapshot IDs; reactions moving/deleting queued cards need tests. Direct creation in combat requires RegisterEntity. Status/Curse playability type-level only.
- Enemy AI fixed attack; enemy/pet powers, Artifact, generic debuffs, full relic/potion coverage, atomic multiselect/random offers not implemented. Hologram and non-Ironclad prototype cards not live verified. Havoc empty draw, Brand no selectable card, exact rounding and temporary strength timing open.
- Search hidden information, known order preservation, sampling and strategy fusion unresolved; search project empty.

## P2 — performance
Regular simulation 323.6 ns (5.2e.1) to 401.4 ns (5.2f.2); cause not profiled. Broad latest slowdown may include measurement environment. Compare same machine/build and profile before optimizing. All measured non-Clone paths 0 B after warmup, not guarantee for buffer growth or arbitrary states.
