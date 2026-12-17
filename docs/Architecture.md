# Architecture
## Projects
Core: state, definitions, effects, events, decisions, RNG and simulator. GameData: static card/buff/relic definitions and specialized handlers. Search: deterministic reference DFS and terminal evaluation. Tests: xUnit. Benchmarks: BenchmarkDotNet. Console: example scenario. All target .NET 8.

## State and ownership
CombatState holds monotonic Entity indices, tombstones, typed creature/card/owned buffers, parallel Attributes, piles, player counters, three PCG32 streams, outcome, effect stack, pending decision and subscriptions. Entity stores Type, DataIndex, DefinitionId, OwnerId. CreatureState shares HP/strength/block/weak/vulnerable; PlayerState holds energy/stars/dexterity and attack/exhaust/HP-loss counters. CardState stores pile and upgrade only. OwnedState stores Amount. Pile None is valid for removed powers. DeleteEntity cascades owned children and unregisters; typed slots retained. Draw top last, ordered removal, centralized MoveCard. Attributes linear small arrays, ref Get/GetOrAdd; absolute overrides vs additive BonusDamage. CopyFrom copies active ranges and deep-copies attributes, reuses capacity. Clone allocates new state then CopyFrom. Never hold refs across mutations. No state-owned static definitions.

## Execution
GameData immutable normal/upgraded definitions, builder and static specialized handler IDs. CombatSimulator.GetLegalActions writes into caller span, returns required count. ApplyAction queues and resolves until decision/terminal. BeginAction and ResolveNext support stepping. LIFO EffectInstance values carry source/target/value/secondary/event; push reverse order. PendingDecision stores selection route/count/optional/upgrade; selection is sequential, not atomic. A card stays Play during suspended execution. No C# stack or closure continuation. Effect budget prevents runaway chains. Multi-hit schedules remaining hits before current hit, so reactions interleave. AutoPlay shares play pipeline; Cascade reserves batch before execution. Replay reuses entity and original target/X; rebuilds effects each execution, finalizes once. Terminal cleanup cancels remaining effects; Feed and fatal attack Thorns apply synchronously before outcome; other queued reactions are not generally drained. CombatEvent carries an attack flag.

## Events
Static EventDefinition bindings; flat subscriber IDs + offsets. Register initial entities at StartCombat, register newly created entities via simulator helpers or RegisterEntity. Calculation handlers synchronous and pure; reaction handlers snapshot IDs into stack in reverse order, skip deleted listeners, new listeners excluded from already emitted event. Nested reactions resolve before older queued reactions. Raw MoveCard does not emit reactions; use ExhaustCard for gameplay exhaust. Buff stacking Unique/Additive/Independent, owner + definition lookup. Raw CreateOwned bypasses stacking. See current source for exact timing and KnownIssues for gaps.

## RNG and future search
DeckRng, EnemyRng, EffectRng copied by value; PCG32 is simulator RNG, not game RNG. Search must sample unknown draw order and random outcomes while preserving known information, avoid strategy fusion and hidden-order leakage. Keep search policy separate; reuse CopyFrom buffers, branch at legal decisions. 6.1a implements perfect-information DFS only; see SearchDesign.md.

Sequential selection continuation is queued before exhaust reactions (5.2g.2b); reactions resolve before the next selection is derived.

3b: EnemyIds is an ordered index of existing enemy entities, not a cached HP predicate. Creation appends, deletion removes in order, CopyFrom copies independently. Consumers still check HP > 0 where previously required. Never hold the span across structural mutation.

6.1b: RandomRollout is a Search-only reusable workspace with caller-owned action RNG, explicit terminal/incomplete results and no retained root reference. See SearchDesign.

6.1c: MonteCarloTreeSearch owns a per-call indexed value-node tree and two reusable simulation workspaces (replay and rollout). Separate MCTS result semantics from DFS. Fixed world, no hidden-information fairness claim. See SearchDesign.

6.2a: Search-only CombatObservation owns a canonicalized private snapshot, exposes known draw positions, unknown membership and legal actions, and produces independent sampled CombatStates. Core unchanged. See SearchDesign for restricted information assumptions and unsupported pending decisions.

6.2c.1: Search-only InformationSetMonteCarloTreeSearch uses per-call action edges and observation-keyed outcome dictionaries; no Core changes. See SearchDesign for restricted information and node-count semantics.


6.2c.3: optional per-call ISMCTS diagnostics collector in Search; default search does not create collector, per-edge projection sets or diagnostic snapshots. Traversal and RNG consumption are shared. Exact keys are still ordinal strings; an internal key-writer overload can serialize diagnostic-only card permutations. No alternative key is consulted for choosing actions or finding nodes. Structural statistics are collected after search; projection data is produced only on newly expanded supported sibling outcomes. No Core/GameData changes.


6.2c.4: ISMCTS decision/edge tree and collector specialized by key type through a shared generic traversal. Compact key contains a private integer payload, used length and hash; an ephemeral probe borrows only the search-owned integer workspace and never enters a dictionary. On miss a fresh exact-sized array is retained as a frozen key. Compact serialization preserves the restricted visible fields and order; attribute presence encoded by masks followed by values. Equality compares complete used payload after hash. Reference string serializer and diagnostic-only card projection remain separate and unchanged. No Core changes, no cross-history or semantic merging.


6.2c.5: Search-only serial WorldSamplingWorkspace owns one reusable CombatState and shuffle array per ISMCTS call. CombatObservation.SampleInto overwrites state from the sanitized template through CopyFrom, restores canonical order into a sliced scratch span and shares Fisher-Yates and RNG initialization with owned Sample. Borrowed mutable world valid until next sampling call; no references retained in nodes/results/rollouts. Public Sample and PIMC still return/use fresh owned worlds. No change to Core, observation visibility, key, traversal, or gameplay. Evaluators must be pure and may not retain a state/ref/span beyond the call (same rule as existing replay/rollout workspaces).

6.3a.1/6.3a.2: privileged exact logical-world key in Search, not shared with InformationKey. Three minimal Core read-only inspection APIs (PCG snapshot, raw attribute span, typed slot counts) exposed internally to Search via friend assembly; no execution changes. Token payload covers state fields, all pile/subscriber order, tombstones, typed cursors and continuations; frozen integer arrays independent of scratch, full collision checking. No backing capacity or dead unreachable typed values. Per-call diagnostics only in DFS/MCTS (ordinary traversal shared). No state references retained and no table lookup affects the algorithm.
