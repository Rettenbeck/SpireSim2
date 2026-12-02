# 5.2g.3a — performance analysis
No production or test source changes. User validated 203 tests in 2c. New benchmark cases: DamagePath (12), ListenerScaling (12), Tombstone (16), CombatTrajectory (2), total 42 plus 20 existing. Not compiled or measured by author (no SDK).

## Existing regression hypotheses
2b to 2c: AreaMultiHit 716 to 1099 ns (+53.5%); SimulationRun 349.8 to 432.4 ns (+23.6%). CopyFrom and allocation counts stable. AstralPulse uses two hits across three enemies, all nonfatal in benchmark. Fatal retaliation branch body is not executed in this scenario. New per-hit Definition lookup for attack flag and CardOverride checks (including repeated entity/attribute access) are plausible costs; JIT code shape and measurement environment also possible. No causal proof. Do not cache attributes across reactions without preserving effect-time semantics. No optimization yet.

## Measurement plan
Run existing 2b and 2c suites on AC, same power mode, idle machine, adjacent runs. Repeat suspicious cases, optionally reverse order. New suite in 3a uses byte-identical engine to 2c. PowerShell from repository root:

```
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter '*GeneralEffectBenchmarks*' '*SimulationBenchmarks*'
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter '*DamagePathBenchmarks*' '*ListenerScalingBenchmarks*' '*TombstoneBenchmarks*' '*CombatTrajectoryBenchmarks*'
```

DamagePath: 1/3 enemies, with/without explicit damage override of same value (6), reset/Strike/AstralPulse. ListenerScaling: 0/1/8/32 synthetic nonmatching player Thorns listeners, reset/attack/register+delete; latter includes entity creation and deletion, not pure subscription cost. Tombstone: 60 living entities, 60/200/500/2000 historical IDs; reset, legal enumeration, attack, card copy. Artificial deleted cards retain typed slots. CombatTrajectory: fixed shuffled 12-card deck, 1/3 enemies, fixed first-attack policy, full terminal trajectory, includes reset and legal enumeration, not search or realistic enemy AI. Setup prints action count, turns and outcome; preserve console output for actions/sec. Setup checks repeatability of count/outcome/turn, not full state. Budget 512 actions; throws on unexpected nontermination or insufficient action buffer. All action benchmarks include CopyFrom except legal enumeration. Reset comparison is diagnostic, not exact isolated cost subtraction. Warmup can hide buffer growth allocations; do not generalize to all states.

If regression reproduces, compare JIT disassembly/profiling on Windows before changing code; no profiler available here. Optional 3b only with measured benefit and full regression suite. Proposed search before Regent: first define observation boundary and deterministic baseline; sample unknown information without leaking RNG or draw order. Search telemetry should measure nodes, actions, copy, evaluation, memory, and branching. Do not implement search policy in benchmark as production logic.
