# 5.2g.2b — Effect order audit

Baseline 5.2g.2a: user reported 187/187, no benchmark rerun because test-only. Performance baseline remains 5.2g.1-fix1.

## Findings and scope
- Fixed: BeginAction previously pushed the next selection after ExhaustCard emitted its reactions. LIFO could skip the remaining selection when hand was empty before a draw reaction, or expose stale options. Queue continuation first; reactions resolve above it. This follows the existing sequential (not atomic) selection contract, not a new game rule. Mandatory and optional synthetic selection tests exercise empty hand, draw, and clone.
- Event snapshots: Emit captures listeners in reverse registration order; InvokeEventHandler skips deleted entities. Existing EventTests covers deletion while paused; new test covers addition during dispatch. No change.
- Cascade: reserve all before execution, immediate finalizer per execution, fallback finalizers remain below batch. New test checks first card can be redrawn by second, before Cascade finalizes. Duplicate fallback finalizer is normally a no-op; terminal cleanup of reserved but unexecuted cards remains unresolved. No refactor.
- Replay: original target retained; DealDamage skips deleted targets, untargeted block still resolves while another enemy lives. New Iron Wave test locks simulator behavior, not independent game confirmation. PenNib/Juggling timing with nested attacks remains open for cross-mechanic audit.
- TurnStart: BeginPlayerTurn resets counters/block, places innate cards, emits OnTurnStart snapshot, then draws. Draw reactions execute before snapshot handlers; new powers registered during draw are excluded. Changing emission timing would change gameplay, so deferred until game rule is confirmed. FirstDraw event remains after these handlers.
- Terminal: UpdateOutcome runs after each effect and clears pending effects/decisions; Feed fatal bonus is synchronous and covered by existing tests. Remaining played/exhaust/damage reactions and unexecuted reserved cards may be discarded/finalized. Do not globally drain effects after victory: that could execute further attacks or self-damage. Need game evidence for which reactions survive terminal and how reserved cards are treated. No semantic change.

## Validation
Five additional test cases; 192 expected. No SDK available, no build/tests/benchmarks executed. Production change limited to reordering two statements in BeginAction. No new persistent fields, allocations or effect types. Rerun Release tests and benchmarks before 5.2g.2c.

Follow-up: user validated 192/192 and 20 benchmarks. Subsequent game experiments on fatal Thorns and Fisticuffs, and Bombardment turn-start observation, are in VerifiedRules.md and CrossMechanicAudit.md.
