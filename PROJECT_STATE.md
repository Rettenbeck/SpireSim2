# Handoff — 5.2g.2a (2026-12-01)
Test-only candidate; build/tests not executed (no dotnet SDK). Last validated baseline 5.2g.1-fix1: user-reported 174/174 and 20 benchmark cases. 85/85 Ironclad singleplayer definitions; five multiplayer deferred. Reference v0.111.1. Search placeholder; enemy AI simplified.

Read AGENTS.md, docs/Architecture.md, docs/VerifiedRules.md and docs/KnownIssues.md. 5.2g.1 changes: additive Vulnerable stage, Unmovable per execution with persistent card marker and turn counter, separate Evil Eye gains, Howl normal finalization, shared Thorns handler, Colossus source filter, character-keyed generation pools. X payment unchanged; user confirmed X attacks consume NextFreeAttack and stars are not discounted. Pool audit: 80 eligible cards, 34 attacks, exact name sets match workbook. Character key uses player DefinitionId (0 Ironclad); unregistered pools empty. No Regent data invented.

Next: validate 5.2g.2a on Windows (187 expected tests) before 5.2g.2b. Open assumptions: zero block does not consume, additional stacks increase available quota, replay counts as separate execution, free autoplay consumes NextFreeAttack (existing behavior). See KnownIssues. No profiling changes.

Latest baseline ns: CopyFrom 20/40/80 206.2/270.5/376.8; Simulation 369.6; Event 684.9; AreaMultiHit 720.6; ReplayAttack 976.2; AutoPlayReshuffle 2467.1. All non-Clone measured cases 0 B. See CSV. Next 5.2g.2 invariants, 5.2g.3 profiling, 5.3 Regent, 6 search.


5.2g.1 validation fix: user reported 172/174 passing on Windows; CrueltyDamage expected 189 instead of 190 (floor(6 * 1.75) = 10), and HowlReturnsToDiscard ignored the initial exhaust counted by CreateCard/MoveCard after StartCombat. Corrected both tests; Howl checks unchanged combat exhaust count across both turns. No production code changes. Corrected candidate subsequently validated by user: 174/174 and all 20 benchmark cases.

5.2g.2a: CombatStateAudit and InvariantTests added in test project only. 13 new cases, 187 expected; not executed. See Testing.md for scope and KnownIssues.md for limitations. No production changes or new rule assumptions. Next 5.2g.2b event/effect timing, then 5.2g.2c cross-mechanic audit.
