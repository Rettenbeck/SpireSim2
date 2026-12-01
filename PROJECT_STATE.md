# Handoff — 5.2g.0 (2026-12-01)
Latest code: 5.2f.2, user-reported 164/164 tests passed. 5.2g.0 is documentation only; no new tests run. 85/85 Ironclad singleplayer entries defined, five multiplayer deferred. Reference v0.111.1. Search project placeholder; enemy AI simplified. Next: 5.2g.1, not yet implemented.

Read AGENTS.md, docs/Architecture.md, docs/VerifiedRules.md and docs/KnownIssues.md first. Inspect actual source before modifying. In particular FinalIroncladData.cs, CombatSimulator.cs, IroncladDynamicData.cs, EventData.cs and FinalIroncladTests.cs. Existing tests may encode incorrect rules and need intentional correction.

## Next phase acceptance
- Cruelty adds 25/50 percentage points to Vulnerable, additive stacks, not post-rounded multiplier.
- Unmovable doubles first N eligible direct card block instances per turn; passive block, potion and Rage excluded. Evil Eye has two block gains; exact single-charge interaction still open. Keep calculations pure; consume only on actual gain.
- Howl from Beyond auto-plays from Exhaust and goes to Discard, no forced exhaust (current handler passes force-exhaust=1).
- Flame Barrier is temporary Thorns, including fully blocked attacks; unify semantics where practical. Colossus lasts one turn.
- X costs unaffected by discounts/increases; free autoplay snapshots current X without payment; replay retains original X. Whether next-free charge is consumed by X attack remains open.
- Generation uniform over player's character Common/Uncommon/Rare; exclude Basic/Ancient/token/multiplayer. Current static Ironclad pools need character-aware design and workbook audit.
- Regression tests, update docs; no speculative performance refactor yet.

Latest baseline ns: CopyFrom 20/40/80 218.6/282.1/389.1; Simulation 401.4; Event 705.0; AreaMultiHit 745.7; ReplayAttack 1044; AutoPlayReshuffle 2638. All non-Clone measured cases 0 B. See CSV. Next 5.2g.2 invariants, 5.2g.3 profiling, 5.3 Regent, 6 search.

New chat: upload this ZIP or provide repository access; ask for read-only handoff review first, then implement 5.2g.1 after confirming understanding. Git tag suggestion: phase-5.2g.0. No Git remote actions performed.
