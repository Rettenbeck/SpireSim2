# SpireSim2 — 6.2c.1
Data-oriented .NET 8 / C# 12 combat simulator for Slay the Spire 2, intended for fast lookahead. Ironclad: 85/85 singleplayer reference entries defined (normal/upgraded); five multiplayer entries deferred. User validated 205/205 tests in both 5.2g.3b variants. 6.1a validated by user: 211/211. 6.1b validated by user: 216/216. 6.1c validated: 222/222. 6.1d and 6.1e validated: 224/224 and 226/226. 6.2a validated: 231/231. 6.2b.2 validated: 237/237. 6.2c.1 candidate: 243 expected, validation pending. Game fidelity is not complete.

Start with [AGENTS.md](AGENTS.md) and [PROJECT_STATE.md](PROJECT_STATE.md). See [architecture](docs/Architecture.md), [decisions](docs/DesignDecisions.md), [mechanics](docs/Mechanics.md), [verified rules](docs/VerifiedRules.md), [known issues](docs/KnownIssues.md), [coverage](docs/IroncladCoverage.md), [testing](docs/Testing.md), [benchmarks](docs/BenchmarkHistory.md), [roadmap](docs/Roadmap.md) and [changelog](docs/Changelog.md). Historical documents in docs/history are archival, not current instructions.

## Run
```sh
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*"
```
NuGet restore required. The reference workbook is in references/; its descriptions are summaries for v0.111.1, not a live game specification. Perfect-information reference DFS is implemented; not a fair live-game solver. See [SearchDesign](docs/SearchDesign.md). Do not equate passing tests with game verification.

Reference example: `dotnet run --project SpireSim2.Console -c Release -- --search`
Search benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*SearchBenchmarks*"`

Rollout benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*RolloutBenchmarks*"` (preserve `Rollout:` setup lines).

MCTS quality example: `dotnet run --project SpireSim2.Console -c Release -- --mcts`
MCTS benchmarks: `dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*MctsBenchmarks*"` (preserve `MCTS:` and `MCTS root:` setup lines). Perfect information only.

Policy experiment: `dotnet run --project SpireSim2.Console -c Release -- --policy` (640 combats; CSV in working directory). Add `--quick` for 20-combat smoke run.


Phase 6.2b.2: `dotnet run --project SpireSim2.Console -c Release -- --pimc --quick` (36 combats), then omit `--quick` for 576 combats and `pimc-results.csv`. 237 expected tests.
