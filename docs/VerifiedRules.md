# Rule evidence
User-confirmed means explicitly clarified by user in project discussion; only Cascade/Replay debug experiments explicitly identified as such in available context. Do not claim every rule independently game-tested. Workbook version v0.111.1; exact game build for individual experiments not recorded. Simulator tests are separate evidence. Pending corrections are in KnownIssues.

| Rule | User-confirmed behavior | Relevant test area |
|---|---|---|
| Bash+ | 10 damage | IroncladBasicTests |
| Forgotten Ritual | Requires exhaust this turn; cost 1 per workbook | IroncladDynamicTests |
| Perfected Strike | Current Strike cards across all five piles including self, generated cards count, transformed identity controls tag | IroncladDynamicTests |
| Giant Rock | 1 energy, 20/24 damage, single target, no Strike tag | IroncladManipulationTests |
| Pact's End | Always playable, effect conditional on at least 3 exhausted cards | IroncladManipulationTests |
| Thrash | Resolve own hits/reactions first; randomly exhaust remaining hand attack; snapshot one hit including current modifiers, no target vulnerable/block, no multiplication by hits or X; permanent additive bonus | IroncladManipulationTests |
| Juggling | Exactly third attack each turn, not every third multiple | ComplexPowerTests |
| Aggression | Random discard attacks without replacement, upgrade and return | ComplexPowerTests |
| Vicious | Positive Vulnerable increments per target including doubling | ComplexPowerTests |
| Inferno/Rupture | HP-loss reactions only own turn; Inferno raw damage without attack modifiers or thorns | ComplexPowerTests |
| Mantle/Inferno stacks | Each power separately loses HP equal to its stack count in one event; primary effects add. Two Mantle (normal/+), two Inferno (normal/+) => 2 HP each, 17 block, 30 AoE across two HP-loss events, Rupture 1 gains 2 strength | AutoPlayTests |
| Havoc | Free play, force exhaust non-powers; powers removed normally | AutoPlayTests |
| Hellraiser | Unique; Strike-named draws auto-play; innate placement not draw | AutoPlayTests |
| Stampede | One random attack per stack, fresh selection | AutoPlayTests |
| Cascade | Reserve all X (+1 upgraded) cards upfront, reshuffle if needed, each selected once; latest clarification: execute and discard sequentially, Cascade discarded last | ReplayTests |
| Replay | N extra executions, same entity, original target even if dead, original X, no extra costs, attack count and played event each execution, one exhaust; Rampage 10+15+20 for Replay 2 | ReplayTests |
| One-Two Punch | Adds to Replay | ReplayTests |
| Free X | Current energy/stars, no payment; normal cost modifiers cannot change X | ReplayTests; new regression needed |
| NextFreeAttack | X attacks consume charge even when paying X; only energy discounted, not stars (user confirmation 2026-12-01) | FinalIroncladTests |
| Forced unplayable | No effect, discard | FinalIroncladTests |
| Cruelty | Add 25/50 percentage points to standard 50% Vulnerable bonus; three normal => 225% total damage | Existing test needs correction |
| Unmovable | First N eligible card executions doubled, passive/potion/Rage excluded; one charge doubles both Evil Eye gains (user confirmation 2026-12-01) | Existing test needs expansion |
| Colossus | One turn | FinalIroncladTests |
| Flame Barrier | Temporary Thorns, fully blocked attacks trigger | FinalIroncladTests |
| Howl | From Exhaust to Discard after autoplay, no inherent exhaust | Existing test needs correction |
| Feed | Fatal increases max and current HP, including last enemy | FinalIroncladTests |
| Stoke | Snapshot exhaust hand, resolve reactions before generation | FinalIroncladTests |
| Generation | Uniform individual Common/Uncommon/Rare cards of player's character; no Basic/Ancient/token/multiplayer | Pool audit and new tests needed |

Test-area names are navigation aids, not claims that every listed nuance has a regression test.

## User game experiments (2026-12-01; exact patch not supplied)
- Iron Wave grants block before damage. Fisticuffs deals damage then grants block based on damage; fatal last-enemy hit grants no block, and its later block cannot absorb retaliation from that hit.
- Thorns still retaliates on fatal attack; simultaneous fatal retaliation kills player and ends run without victory reward. Defeat takes precedence. General reaction boundary beyond Thorns not yet verified.
- Bombardment can be drawn and exhausted by Tyranny or Toasty Mittens at turn start and auto-play that same turn start. Internal event phases and ordering of newly activated powers remain unknown. User reports interaction order changed in a patch.
