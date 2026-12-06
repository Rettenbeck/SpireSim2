# Handoff — 6.1d
Candidate: end-to-end policy evaluation, four scenarios, five budgets, 32 seeds each; 224 expected tests, 70 unchanged benchmark cases. Author has no SDK; compilation and execution pending.

Validated 6.1c (222/222 user tests): deterministic perfect-information UCT MCTS, compact indexed tree, replay from root, reusable rollout workspace, robust child, explicit budgets and root statistics. Six new tests (222 expected), four benchmark cases (70 total), console exact-branch quality experiment. Not compiled or executed by author (SDK unavailable). Core, GameData, DFS, RandomRollout and existing tests unchanged.

Last validated: 6.1b user reported 216/216 tests. Rollouts 1/3 enemies: 10.27/11.25 us, zero measured allocations, 256/0 wins out of 256 each, no cutoffs. Raw report and setup output archived. 6.1a user validated 211/211; DFS depth 2/4: 10.06/54.02 us, 18/94 nodes, both BestFound fitness 1. Both 3b variants validated (205 tests each); full optimization provisionally selected. Ironclad 85/85 singleplayer definitions, five multiplayer deferred; workbook v0.111.1. Enemy AI simplified.

Read AGENTS.md, Architecture, VerifiedRules, KnownIssues and SearchDesign. Next: validate 6.1d and analyze full combat results before 6.2a observation model. Fixed root RNG and draw order; not a fair live-game policy. No transpositions or new game rules. Historical development in Changelog and history; future ideas in FutureExtensions.
