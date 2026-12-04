# Handoff — 5.2g.3b (2026-12-04)
Targeted optimization candidate; build/tests not executed (no dotnet SDK). Last validated: 5.2g.3a, user-reported 203/203 and 62 benchmark cases. Expected 205 tests. 85/85 Ironclad singleplayer definitions; five multiplayer deferred. Reference v0.111.1. Search placeholder; enemy AI simplified.

Read AGENTS.md, docs/Architecture.md, docs/VerifiedRules.md and docs/KnownIssues.md. 5.2g.1 changes: additive Vulnerable stage, Unmovable per execution with persistent card marker and turn counter, separate Evil Eye gains, Howl normal finalization, shared Thorns handler, Colossus source filter, character-keyed generation pools. X payment unchanged; user confirmed X attacks consume NextFreeAttack and stars are not discounted. Pool audit: 80 eligible cards, 34 attacks, exact name sets match workbook. Character key uses player DefinitionId (0 Ironclad); unregistered pools empty. No Regent data invented.

Next: validate index-only and combined 3b against 3a; then phase 6.0 search before Regent. Open assumptions: zero block does not consume, additional stacks increase available quota, replay counts as separate execution, free autoplay consumes NextFreeAttack (existing behavior). See KnownIssues. No causal profiling yet.

Latest baseline ns: CopyFrom 20/40/80 207.0/272.8/379.8; Simulation 432.4; Event 714.4; AreaMultiHit 1099; ReplayAttack 1088; AutoPlayReshuffle 2631. All non-Clone measured cases 0 B. See CSV. Historical 2c baseline; latest 3a baseline in docs/history. Search before Regent.


5.2g.1 validation fix: user reported 172/174 passing on Windows; CrueltyDamage expected 189 instead of 190 (floor(6 * 1.75) = 10), and HowlReturnsToDiscard ignored the initial exhaust counted by CreateCard/MoveCard after StartCombat. Corrected both tests; Howl checks unchanged combat exhaust count across both turns. No production code changes. Corrected candidate subsequently validated by user: 174/174 and all 20 benchmark cases.

5.2g.2a: CombatStateAudit and InvariantTests added in test project only. 13 new cases, subsequently validated by user: 187/187. See Testing.md for scope and KnownIssues.md for limitations. No production changes or new rule assumptions. Next 5.2g.2b event/effect timing, then 5.2g.2c cross-mechanic audit.

5.2g.2b: selection continuation now queued before exhaust reactions. Five new test cases, user subsequently validated 192/192 and supplied all 20 benchmarks. TurnStart and terminal game timing remain open; see docs/EffectOrderAudit.md.

5.2g.2c: fatal attack retaliation before deletion/outcome, attack flag for Thorns, absolute overrides at damage/block resolution, remove execution-only marker on card copy. Eleven new test cases, user validated 203/203. See CrossMechanicAudit.md. General terminal and TurnStart timing still open.

5.2g.3a: four new benchmark classes, 42 new cases (62 total); no production or test source changes. See PerformanceAnalysis.md. Search before Regent is proposed; exact search algorithm remains open.

5.2g.3a validated: 203 tests and 62 cases. 3b adds ordered enemy index, two tests, single-pass override lookup and cold fatal helper. See TargetedOptimization.md.
