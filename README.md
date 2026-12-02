# SpireSim2 — 5.2g.2c
Data-oriented .NET 8 / C# 12 combat simulator for Slay the Spire 2, intended for fast lookahead. Ironclad: 85/85 singleplayer reference entries defined (normal/upgraded); five multiplayer entries deferred. User validated 187/187 tests in 5.2g.2a. This effect-order candidate adds five cases (192 expected), not yet build/test validated; game fidelity is not complete.

Start with [AGENTS.md](AGENTS.md) and [PROJECT_STATE.md](PROJECT_STATE.md). See [architecture](docs/Architecture.md), [decisions](docs/DesignDecisions.md), [mechanics](docs/Mechanics.md), [verified rules](docs/VerifiedRules.md), [known issues](docs/KnownIssues.md), [coverage](docs/IroncladCoverage.md), [testing](docs/Testing.md), [benchmarks](docs/BenchmarkHistory.md), [roadmap](docs/Roadmap.md) and [changelog](docs/Changelog.md). Historical documents in docs/history are archival, not current instructions.

## Run
```sh
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.sln -c Release
dotnet run --project SpireSim2.Console -c Release
dotnet run --project SpireSim2.Benchmarks -c Release -- --filter "*"
```
NuGet restore required. The reference workbook is in references/; its descriptions are summaries for v0.111.1, not a live game specification. Search is not implemented. Do not equate passing tests with game verification.
