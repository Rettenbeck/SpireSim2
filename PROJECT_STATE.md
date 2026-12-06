# Handoff — 6.1b (2026-12-04)
Candidate: reusable RandomRollout workspace, uniform legal decisions, separate caller-owned PCG32, terminal evaluator, action limit and cancellation. Five new tests (216 expected), two new benchmark cases (66 total). Not compiled or executed by author (SDK unavailable). Core, GameData and DFS unchanged from 6.1a.

Last validated: 6.1a user reported 211/211 tests and exact console result. DFS depth 2/4: 10.06/54.02 us, 18/94 nodes, 17/93 actions, 3/37 terminals, 10/27 cutoffs, both BestFound fitness 1. Raw report and setup output archived. Both 3b variants validated (205 tests each); full optimization provisionally selected. Ironclad 85/85 singleplayer definitions, five multiplayer deferred; workbook v0.111.1. Enemy AI simplified.

Read AGENTS.md, Architecture, VerifiedRules, KnownIssues and SearchDesign. Next: validate 6.1b then 6.1c deterministic UCT MCTS. Rollouts sample actions, not hidden worlds; fixed root RNG and draw order. No fair live-game policy yet. No transpositions or new game rules. Historical development in Changelog and history; future ideas in FutureExtensions.
