# Mechanics

- DoubleVulnerable doubles current target stacks after damage, only if target survives.
- Headbutt uses existing selection route to Draw (top is last).
- Whirlwind snapshots energy at play time.
- Existing terminal resolution may skip subsequent effects after lethal damage; not changed.
- Forgotten Ritual deferred pending clarification of play condition.
- Power lifecycle, exhaust events and dynamic effects deferred.

## Phase 5.2b
- Perfected Strike counts current definitions in all five piles including Play and Exhaust; generated cards count. TransformCard preserves entity and pile, clears card attributes, refreshes subscriptions, and explicitly sets upgrade status. Currently only callable at a stable action boundary; transformation effects remain future work.
- Five player counters are copied by value. Exhaust counts entries into Exhaust after combat starts (including direct creation there); HP loss counts positive actual loss, including direct loss and reactive damage, not blocked damage. Turn counters reset at start of player turn; enemy-phase losses count toward combat total but not the next player turn.
- Temporary Strength uses a creature attribute and expires at the end of that creature's turn. Mangle therefore affects the upcoming enemy turn. No Artifact interaction yet.
- Dynamic effects use static specialized handlers; Stomp and Forgotten Ritual currently use explicit card-ID checks. Dynamic damage/block do not yet honor absolute card-instance damage/block overrides; revisit with phase 5.2c.
- Body Slam uses current block as base damage and normal attack modifiers. Expect a Fight uses signed Strength; Ashen Strike counts current Exhaust pile. These interpretations and temporary Strength timing are not independently verified.
- Forgotten Ritual costs 1 in both variants per spreadsheet; requires an exhaust this turn per user clarification.

## Phase 5.2c
Thrash snapshots one targetless hit before exhausting the selected attack, after its own two hits. BonusDamage is additive and copied with card attributes. Preview uses the same calculation event pipeline, with TargetId=-1; handlers must tolerate this. Dynamic preview currently dispatches known specialized IDs explicitly. Pact's End is always playable. Giant Rock costs 1 and deals 20/24. Transformation clears attributes and owned children. ExhaustBatch snapshots hand IDs; reactions that move/delete other queued cards are not fully validated. Raw state MoveCard remains a low-level operation without reaction events; terminal cleanup suppresses reactions. Upgrade selection filters already upgraded cards. Buff stacking deferred to 5.2d.

## Phase 5.2d.1
BuffDefinition stores stacking mode; ApplyBuff uses owner + definition identity, Independent always creates. Raw CreateOwned remains a setup escape hatch. ReduceBuff deletes at zero. Powers move to None (not Exhaust); entity remains for event references. Rupture uses IsPlayerTurn (including end-turn reactions before enemy phase), copied with state. Positive actual player HP loss and positive block gain emit events. Juggernaut deals fixed damage, absorbs block, emits AfterDamageApplied; no Strength/Weak/Vulnerable scaling assumed. Demon Form uses existing OnTurnStart timing after draw. Buff definitions currently separate from event definitions in static GameData. Terminal effects still cancel queued reactions. Enemy powers and generic debuff application not implemented. AfterBuffApplied deferred. Existing direct CreateOwned callers bypass stacking intentionally for compatibility.

## Phase 5.2d.2
- Corruption uses generic CalculateEnergyCost and CalculateCardExhaust calculations, with CardType in CalculationContext. Exhaust is snapshotted at play initiation; currently only fixed-cost Skills exist. Cost modifiers that increase cost after Corruption and future X-cost Skills require explicit precedence rules.
- AfterCardPlayed.Value now carries the attack count at emission. Juggling copies the third attack of each turn (not every multiple of three), additive copies; overflow goes to discard. Copies preserve instance attributes. Innate upgrades for Juggling and Aggression.
- Vicious receives one AfterVulnerableApplied event per target with a positive increment, including doubling existing Vulnerable. No Artifact handling yet.
- Pyre, Crimson Mantle, Aggression and Inferno use the existing post-draw OnTurnStart timing. Mantle and Inferno stack additively in effect magnitude, with one HP loss per buff at turn start; exact repeated-power behavior is unverified. Aggression retrieves up to Amount random attacks without replacement, limited by hand capacity. Inferno uses raw reactive damage (block applies, no damage modifiers or AfterDamageApplied event); exact damage-event semantics require verification. Existing terminal cancellation rules remain.
- Stampede, Hellraiser, Cruelty and Unmovable deferred. No new benchmarks in this phase; previous benchmark suite retained.

## Phase 5.2e.1
- AutoPlay uses the same queued card effects and finish path as manual play. No energy or stars are paid; X is assumed zero for free plays. Single-target attacks select a random living enemy. AutoPlay bypasses manual affordability/conditional play checks. Havoc forces exhaust for non-powers; powers retain their normal removal behavior (unverified).
- Cascade resolves one top card at a time, including nested decisions, and stops when draw pile is empty (no automatic reshuffle for top-card play). Upgrade adds one even at X=0.
- Draw with listeners resolves one card and its reactions before the next; without listeners the previous fast path remains. Innate placement does not emit draw events. Hellraiser uses Strike tags and unique stacking; Stampede selects a fresh random attack per stack at turn end. These details need game validation.
- Finish events capture attack ordinal at play initiation to avoid miscounting nested plays. Existing PenNib timing and lethal cleanup remain limitations.
- Crimson Mantle and Inferno card applications add one to HpLossPerTurn independently of primary amount; each power emits a single HP loss event per turn. Direct ApplyBuff is a low-level primary-amount operation and does not update secondary attributes.

## Phase 5.2f.1 (partial final phase)
- Free X-cost plays use current energy or stars without paying. Stars are an analogy, not independently verified.
- Cascade reserves the complete batch in Play before any execution, reshuffling discard when needed. Finalizers run in selection order after the batch. No selected card can be reshuffled by that batch. Nested batches have their own finalizers. Whether newly generated discard cards during execution can be selected is not confirmed; this implementation selects up front.
- Replay attribute counts additional executions; each execution rebuilds effects and increments attack count and emits AfterCardPlayed. One final pile movement. X is retained from initial play; dead targets are randomly retargeted. These last two details and final exhaust timing are assumptions. Terminal cleanup still cancels outstanding reactions.
- One-Two Punch uses a turn-local NextAttackReplay attribute; each next attack consumes one charge, and replay executions do not consume additional charges. Stacking with other replay sources is additive (assumption).
- Brand, Fight Me!, Dominate use existing selection, damage and debuff mechanics. Brand grants strength even with no selectable hand card (assumption).
- Remaining cards: Battle Trance, Colossus, Cruelty, Drum of Battle, Flame Barrier, Howl from Beyond, Infernal Blade, Pillage, Unrelenting, Feed, Stoke, Unmovable.
- No local .NET SDK; new tests and benchmarks are not executed. This is a partial delivery, not complete Ironclad coverage.

## Phase 5.2f.2
Replay retains original target; no retarget RNG. Cascade reserves all candidates before execution and finalizes each after its execution (older batch finalizers are harmless no-ops). Status/Curse types are currently unplayable and forced plays discard without events. This is a type-level approximation; playable statuses/curses will need explicit metadata later. Fatal max HP is applied synchronously on lethal damage before terminal cleanup. No minion-specific Fatal exclusions yet. Generation uses uniform static Common/Uncommon/Rare Ironclad pool from spreadsheet, excluding multiplayer/basic/ancient; no rarity weighting. Temporary free attacks and draw lock reset at next player turn. X-cost discounts remain unresolved. Cruelty multiplies already rounded damage; stacking and rounding not game-verified. Unmovable tracks positive card block gains while calculation subscribers exist; stacking and mid-turn application need validation. Flame Barrier and Colossus expire at next player turn; Howl re-exhausts and emits exhaust event (unverified). Stoke snapshots hand and generates after exhaust reactions. Direct state creation after combat start requires RegisterEntity for card subscriptions. No SDK available; new tests authored but not executed.
