# SpireSim2 — Phase 3
.NET 8 / C# 12. Combat foundation, basic rules and interruptible card selection; search remains empty.

## Run
```sh
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release
dotnet run --project SpireSim2.Benchmarks -c Release
```
NuGet restore required for tests and benchmarks. No .NET SDK was available in the generation environment; compilation, tests and benchmarks have not been executed.

## Design
Entity IDs are monotonically allocated array indices within a state lineage. Deleted entities are tombstones; typed slots are retained in this initial implementation. Owned entities cascade on deletion. Cards remain entities when exhausted. Draw top is the last element. Pile moves preserve order. Attributes use linear lookup and owned arrays; CopyFrom deep copies used values and reuses destination capacity. Never retain ref returns or spans across structural mutations or CopyFrom; never assign an Attributes struct from another entity/state (it contains an array reference). Public state mutation is intended for trusted engine code, not arbitrary external input. Three PCG32 streams are simulated, not the game's RNG. ShuffleDrawPile shuffles the entire pile; preserving known order is a future search-layer responsibility.

Phase 2 will add immutable definitions, effect stack, pending decisions, event registry and simulator. Current clone benchmarks cover only the foundation, not full combat. No C++ card rules have been ported yet.

## Phase 2

StarterData contains Strike (6/9), Defend (5/8), Bash (8/11, Vulnerable 2/3), taken from the C++ card pool, and a placeholder enemy with a fixed 6-damage attack. Not a verified current STS2 ruleset. StartCombat expects a prepared draw pile; StarterData.CreateScenario shuffles it. The simulator uses 3 energy, 5 draws, hand limit 10, weak 75%, vulnerable 150%, duration ticks at owner end turn. Card attributes AttackDamage, BlockValue and EnergyCost are absolute overrides. No pets, powers, events, retain, frail, enemy AI or player selections yet. Terminal combat cancels remaining effects and moves played cards to their final piles. GameData must be shared unchanged across clones. Effects are copied as value-only entries; BeginAction/ResolveNext allow cloning mid-resolution, but actual pending decisions arrive in phase 3. GetLegalActions returns required count even when the supplied span is too short. The simulator assumes valid scenario definitions and no external state mutation during resolution.

Run `dotnet test -c Release`, `dotnet run --project SpireSim2.Console -c Release`, and `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter '*'`. To compare phase 1 use `--filter '*CloneBenchmarks*'`. SimulationBenchmarks includes CopyFrom plus one Strike, not a complete combat. No SDK available in generation environment; build/test results pending.

Phase 1 baseline (user machine, .NET 8.0.34): 20/40/80 cards Clone 550.5/663.7/896.8 ns, 2712/3632/5472 B; CopyFrom 191.7/254.5/359.5 ns, zero allocated bytes in all three cases.

## Phase 3

Phase 2 validated by user: 13/13 tests, SimulationBenchmarks.Run 250.1 ns, zero allocated bytes. Phase 3 adds PendingDecision (value-only), SelectCard and FinishSelection actions, and MoveSelectedCards effects. Hologram uses prototype values (1 energy, 3/5 block, discard to hand); the prototype does not specify exhaust, so neither variant exhausts here. No current-game verification. The original scenario remains unchanged.

ApplyAction resolves until the next decision or terminal state. ResolveNext refuses to run while a decision is pending. Selection options are derived from visible piles; no list or hidden information is stored. The selection effect is popped before pausing; PendingDecision contains its continuation, and remaining effects stay on the stack. Each selection moves one card immediately; a new selection effect is scheduled if more remain. Required selections take up to the requested number, stopping on empty source or full hand; optional selections may stop at any point. A single candidate is still an explicit action. This is not a general atomic multi-card selection or a random-offer system. External mutation while paused is unsupported. No event system yet. The additional SecondaryValue field carries a packed selection route, not a separate heap object.

Seven new test cases (20 total expected). DecisionBenchmarks measures full play/selection, resume from a copied pending state, and legal choice enumeration. Run `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter '*DecisionBenchmarks*'`. SDK unavailable here; compilation and execution pending.

## Phase 4
Flat subscription registry (IDs + offsets), synchronous calculation handlers and stack-based reaction handlers. Definitions live in GameData; delegates must be stateless and calculation handlers must not mutate state or subscriptions (contract, not enforced). StartCombat registers existing entities; during combat use simulator.CreateOwned or RegisterEntity after direct creation. Deletion unregisters recursively. Reaction dispatch snapshots IDs in reverse order on the effect stack; deleted listeners are skipped, newly registered listeners do not join an already emitted event. Enqueue multiple effects in reverse execution order. Event payload is copied inline in every EffectInstance. Damage events carry actual HP loss; reactive damage bypasses attack modifiers and does not emit another damage event. Lethal combat still cancels pending reactions as in phase 2. TurnStart currently fires for player after drawing; enemy turn start not yet exposed. Pen Nib, Thorns, Plating and Discount are illustrative rules, not verified against the current game. Bag of Preparation follows the old relic pool (+2 after first draw). No automatic registration for raw state creation during combat. Phase 3 scope conflicts fixed. Seven new tests (27 total); EventBenchmarks.Run measures copy + strike with Pen Nib and Thorns. No SDK available here; compilation and benchmarks pending.

Phase 3 baseline (ns): Clone 554.6/684.0/962.6; CopyFrom 194.9/267.1/378.0 (20/40/80 cards); FullSelection 305.267; ResumeSelection 198.584; LegalSelections 9.678; Simulation Run 254.2. CopyFrom and simulation benchmarks reported zero allocations.

## Phase 5.1 – General effects

Adds 14 prototype card definitions (18 total), normal/upgraded variants. Source: original `include/Core/Card/card_pool.hpp`; values are not verified against the live game. Multi-hit uses a value-only repeat continuation; each hit resolves its events before the next hit. All-enemy effects enqueue targets in entity order; random targeting samples living enemies from EffectRng per hit. X costs consume current energy or stars once, before effects; fixed star costs are checked independently. X ignores energy discounts for the variable portion. Retain skips end-turn discard; Innate draws first from the draw pile and counts toward the first five draws, up to hand capacity. Generated cards overflow to discard; HP loss bypasses block and does not emit attack damage events. Specialized handlers live in GameData and must enqueue persistent continuations if they need to pause. UpgradeHand upgrades all cards currently in hand. No new CombatState fields or EffectInstance fields.

Known limitations: card-level targeting shared by effects; no per-effect target override API, replay, general dynamic value sources, selected-card upgrades, transformation, Forge/Vigor, power lifecycle, or complete character coverage yet. Existing terminal/event timing approximations remain. New definitions are examples from the prototype, not current-game verification. No SDK available in authoring environment; build/test pending (35 expected test cases).

Phase 4 baseline (ns): Clone 20/40/80: 586.1/721.7/930.2; CopyFrom: 205.5/266.9/372.3; FullSelection 394.94; ResumeSelection 193.61; LegalSelections 11.24; Run 327.7 and Event Run 540.0 (class assignment inferred from report order). All except Clone reported zero allocations.

Run `dotnet test SpireSim2.sln -c Release` and `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*GeneralEffectBenchmarks*"`.

## Phase 5.2a
20 additional Ironclad cards from the supplied v0.111.1 spreadsheet; Bash+ corrected to 10. 25 of 85 singleplayer cards defined, 38 cards across all characters. See docs/IroncladCoverage.md, docs/Mechanics.md and docs/BenchmarkHistory.md. 42 additional parameterized test cases (77 expected total). No runtime state layout changes. Forgotten Ritual and other ambiguous/advanced cards deferred. Build/test not executed in authoring environment.

## Phase 5.2b
14 additional Ironclad cards, 39/85 singleplayer cards, 52 total. Five player counters, dynamic costs and play condition, temporary Strength and stable-boundary transformation. 17 additional xUnit cases (both variants exercised inside 14 theory cases), 94 expected total. See docs/Mechanics.md for limitations. No SDK available in authoring environment; build/tests pending.

## Phase 5.2c
11 Ironclad cards plus Giant Rock. New manipulation tests: expected 104 total test cases. No SDK available in authoring environment; compile and run locally. Existing benchmarks retained. Dedicated manipulation benchmarks and broader interaction tests still pending.

### Phase 5.2d.1
Six powers, 56/85 regular Ironclad cards, 70 total card IDs excluding None. 116 expected tests (104 previously passed + 12 new). New PowerBenchmarks. Build/tests not executed in authoring environment (no .NET SDK). See docs/Mechanics.md for assumptions.

## Phase 5.2d.2
Nine additional Ironclad powers (including Ancient Corruption), 79 total cards, 65/85 singleplayer list entries. 13 additional test cases, 129 expected total; compilation and execution pending on a .NET SDK machine. See docs/Mechanics.md for assumptions. Existing benchmark suite unchanged.

Phase 5.2e.1: Havoc, Cascade, Hellraiser, Stampede; shared queued automatic play, draw events, stacked HP loss corrections. 137 expected tests (129 previously validated, 8 new). No local SDK validation.

### Phase 5.2f.1
Partial final phase: Cascade reservation and reshuffle, free X-cost correction, replay, One-Two Punch, Brand, Fight Me!, Dominate. 73/85 Ironclad cards, 87 total. 148 expected test cases (137 baseline + 11 new), not locally compiled. Two new ReplayBenchmarks. See docs/Mechanics.md for assumptions and remaining work.

Phase 5.2f.2: final twelve Ironclad definitions, replay target correction, Cascade finalization, unplayable status placeholder. Expected 164 tests (148 validated baseline + 16 new cases); not compiled in authoring environment.
