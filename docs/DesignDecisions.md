# Architecture decisions (reconstructed from discussion and code)
Accepted unless marked future. Historical rationale is reconstructed, not a verbatim transcript.

| ADR | Decision | Rationale / rejected alternative |
|---|---|---|
| 001 | C# rewrite with selective C++ port | Old ECS overallocated components, copied effects and large RNG state; avoid direct structural port. |
| 002 | Stable monotonic IDs, tombstones | References survive movement and cloning; avoid reuse/generation complexity. |
| 003 | Typed arrays and small structs | Avoid per-entity object graph and virtual dispatch. |
| 004 | Immutable shared definitions | Avoid copying static card data; builder and specialized handlers instead of generic effect-ID pool. |
| 005 | Persistent LIFO effect stack | Clone mid-card; reject recursive suspended calls and closures. |
| 006 | Explicit pending decisions | One action interface for play and selection; independently resume branches. |
| 007 | Flat subscription registry | Compact deterministic dispatch instead of per-entity maps. |
| 008 | Pure synchronous calculations, queued reactions | Fast previews and deterministic nested ordering. |
| 009 | Three PCG32 streams | Small copyable state; separate deck/enemy/effect randomness. |
| 010 | Reusable CopyFrom buffers | Avoid per-node allocations; copy active counts. |
| 011 | Replay same entity | Preserve instance modifiers and original X/target; no extra card copy. |
| 012 | Separate search | Hidden information sampling belongs to search, not simulator. |
| 013 | Ordered pile arrays, linear removal | No per-card position bookkeeping; hand order preserved. |
| 014 | Sparse dynamic attributes | Rare modifiers should not enlarge every card. |
| 015 | Static buff stacking metadata | Centralize Unique/Additive/Independent; no dictionary index initially. |
| 016 | Fatal before terminal cleanup | Avoid running arbitrary effects after victory. |
| 017 | Incremental delivery | User validates each phase with tests and benchmarks; optimize after profiling. |
| 018 | Character-specific generation (future) | Uniform precomputed eligible pools, no per-play allocation; source card does not determine pool. |
